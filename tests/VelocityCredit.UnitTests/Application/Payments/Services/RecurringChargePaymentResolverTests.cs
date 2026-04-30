using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Repositories.Lending;
using VelocityCredit.Application.Abstractions.Repositories.Payments;
using VelocityCredit.Application.Payments.Services;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Payments.Services;

/// <summary>
/// Unit tests for <see cref="RecurringChargePaymentResolver"/>. Phase 02 §11.2.
/// Covers idempotent replay, missing-mandate, mandate-not-active, last-EMI loan
/// close, mandate counter updates, and amount-cap enforcement (delegated to the
/// domain method).
/// </summary>
public class RecurringChargePaymentResolverTests
{
    private readonly Mock<IUnitOfWork> _uow = new();
    private readonly Mock<IPaymentRepository> _payments = new();
    private readonly Mock<IPaymentStatusHistoryRepository> _history = new();
    private readonly Mock<IAutoDebitMandateRepository> _mandates = new();
    private readonly Mock<ILoanRepository> _loans = new();

    public RecurringChargePaymentResolverTests()
    {
        _uow.SetupGet(u => u.Payments).Returns(_payments.Object);
        _uow.SetupGet(u => u.PaymentStatusHistory).Returns(_history.Object);
        _uow.SetupGet(u => u.AutoDebitMandates).Returns(_mandates.Object);
        _uow.SetupGet(u => u.Loans).Returns(_loans.Object);
    }

    private RecurringChargePaymentResolver Resolver() =>
        new(_uow.Object, NullLogger<RecurringChargePaymentResolver>.Instance);

    private static AutoDebitMandate ActiveMandate(Guid loanId, string subId = "sub_1", decimal cap = 10000m) =>
        new()
        {
            Id = Guid.NewGuid(),
            LoanId = loanId,
            BorrowerId = Guid.NewGuid(),
            RazorpaySubscriptionId = subId,
            Status = MandateStatus.Active,
            MaxAmount = cap,
            Frequency = "monthly",
        };

    private static Emi BuildEmi(Guid loanId, int n, decimal amount, decimal principal, EmiStatus status = EmiStatus.Due) =>
        new()
        {
            Id = Guid.NewGuid(),
            LoanId = loanId,
            InstallmentNumber = n,
            DueDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1)),
            TotalAmount = amount,
            PrincipalComponent = principal,
            InterestComponent = amount - principal,
            RemainingBalance = 0m,
            Status = status,
        };

    private static Loan BuildLoan(Guid loanId, params Emi[] emis)
    {
        var loan = new Loan
        {
            Id = loanId,
            LoanNumber = "L-1",
            BorrowerId = Guid.NewGuid(),
            LoanProductId = Guid.NewGuid(),
            PrincipalAmount = 100000m,
            EmiAmount = 5000m,
            TenureMonths = 12,
            OutstandingPrincipal = 100000m,
            OutstandingAmount = 100000m,
            Status = LoanStatus.Active,
            DisbursedAmount = 100000m,
        };
        foreach (var e in emis) loan.Emis.Add(e);
        return loan;
    }

    [Fact]
    public async Task Idempotent_replay_returns_existing_payment_without_side_effects()
    {
        var existing = new Payment { Id = Guid.NewGuid(), RazorpayPaymentId = "pay_1", Status = PaymentStatus.Captured };
        _payments.Setup(p => p.GetByRazorpayPaymentIdAsync("pay_1", default))
            .ReturnsAsync(existing);

        var result = await Resolver().ResolveAsync(
            "sub_1", "pay_1", 500_00, DateTime.UtcNow, "upi", default);

        result.Payment.Should().BeSameAs(existing);
        result.AlreadyExisted.Should().BeTrue();

        _mandates.Verify(m => m.GetByRazorpaySubscriptionIdAsync(It.IsAny<string>(), default), Times.Never);
        _loans.Verify(l => l.GetByIdWithDetailsAsync(It.IsAny<Guid>(), default), Times.Never);
        _payments.Verify(p => p.AddAsync(It.IsAny<Payment>(), default), Times.Never);
    }

    [Fact]
    public async Task Throws_when_mandate_not_found()
    {
        _payments.Setup(p => p.GetByRazorpayPaymentIdAsync(It.IsAny<string>(), default)).ReturnsAsync((Payment?)null);
        _mandates.Setup(m => m.GetByRazorpaySubscriptionIdAsync("sub_404", default))
            .ReturnsAsync((AutoDebitMandate?)null);

        var act = async () => await Resolver().ResolveAsync(
            "sub_404", "pay_1", 500_00, DateTime.UtcNow, null, default);

        await act.Should().ThrowAsync<RecurringChargeForUnknownMandateException>()
            .WithMessage("*sub_404*");
    }

    [Theory]
    [InlineData(MandateStatus.Created)]
    [InlineData(MandateStatus.Authenticated)]
    [InlineData(MandateStatus.Paused)]
    [InlineData(MandateStatus.Cancelled)]
    [InlineData(MandateStatus.Expired)]
    public async Task Throws_when_mandate_not_active(MandateStatus status)
    {
        _payments.Setup(p => p.GetByRazorpayPaymentIdAsync(It.IsAny<string>(), default)).ReturnsAsync((Payment?)null);
        var mandate = ActiveMandate(Guid.NewGuid());
        mandate.Status = status;
        _mandates.Setup(m => m.GetByRazorpaySubscriptionIdAsync("sub_1", default)).ReturnsAsync(mandate);

        var act = async () => await Resolver().ResolveAsync(
            "sub_1", "pay_x", 500_00, DateTime.UtcNow, null, default);

        await act.Should().ThrowAsync<RecurringChargeForUnknownMandateException>()
            .WithMessage($"*'{status}'*");
    }

    [Fact]
    public async Task Throws_when_no_outstanding_emi()
    {
        var loanId = Guid.NewGuid();
        var mandate = ActiveMandate(loanId);
        var paidEmi = BuildEmi(loanId, 1, 5000m, 4000m, status: EmiStatus.Paid);
        _payments.Setup(p => p.GetByRazorpayPaymentIdAsync(It.IsAny<string>(), default)).ReturnsAsync((Payment?)null);
        _mandates.Setup(m => m.GetByRazorpaySubscriptionIdAsync("sub_1", default)).ReturnsAsync(mandate);
        _loans.Setup(l => l.GetByIdWithDetailsAsync(loanId, default)).ReturnsAsync(BuildLoan(loanId, paidEmi));

        var act = async () => await Resolver().ResolveAsync(
            "sub_1", "pay_x", 500_00, DateTime.UtcNow, null, default);

        await act.Should().ThrowAsync<RecurringChargeForUnknownMandateException>()
            .WithMessage("*No outstanding EMI*");
    }

    [Fact]
    public async Task Successful_charge_creates_payment_marks_emi_paid_and_updates_mandate_counters()
    {
        var loanId = Guid.NewGuid();
        var mandate = ActiveMandate(loanId, cap: 10000m);
        var emi1 = BuildEmi(loanId, 1, 5000m, 4000m);
        var emi2 = BuildEmi(loanId, 2, 5000m, 4000m, status: EmiStatus.Upcoming);
        var loan = BuildLoan(loanId, emi1, emi2);

        _payments.Setup(p => p.GetByRazorpayPaymentIdAsync("pay_x", default)).ReturnsAsync((Payment?)null);
        _mandates.Setup(m => m.GetByRazorpaySubscriptionIdAsync("sub_1", default)).ReturnsAsync(mandate);
        _loans.Setup(l => l.GetByIdWithDetailsAsync(loanId, default)).ReturnsAsync(loan);
        _payments.Setup(p => p.GetNextPaymentNumberSequenceAsync(default)).ReturnsAsync(42);

        Payment? added = null;
        _payments.Setup(p => p.AddAsync(It.IsAny<Payment>(), default))
            .Callback<Payment, CancellationToken>((p, _) => added = p)
            .ReturnsAsync((Payment p, CancellationToken _) => p);

        var chargedAt = new DateTime(2026, 5, 1, 12, 0, 0, DateTimeKind.Utc);
        var result = await Resolver().ResolveAsync(
            "sub_1", "pay_x", 500_000, chargedAt, "upi", default);

        result.AlreadyExisted.Should().BeFalse();
        added.Should().NotBeNull();
        added!.RazorpayPaymentId.Should().Be("pay_x");
        added.Amount.Should().Be(5000m);
        added.PaymentType.Should().Be(PaymentType.AutoDebit);
        added.Status.Should().Be(PaymentStatus.Captured);
        added.Receipt.Should().Be($"AD:{mandate.Id}:1");
        added.PaymentNumber.Should().Be("VCP-20260501-00042");
        added.EmiId.Should().Be(emi1.Id);
        added.PaymentMethod.Should().Be("upi");

        emi1.Status.Should().Be(EmiStatus.Paid);
        loan.PaidEmiCount.Should().Be(1);

        mandate.LastChargeAmount.Should().Be(5000m);
        mandate.LastChargedAt.Should().Be(chargedAt);
        mandate.TotalChargedCount.Should().Be(1);

        _history.Verify(h => h.AddAsync(It.IsAny<PaymentStatusHistory>(), default), Times.Once);
    }

    [Fact]
    public async Task Selects_due_emi_with_smallest_installment_number_first()
    {
        var loanId = Guid.NewGuid();
        var mandate = ActiveMandate(loanId);
        var paidE = BuildEmi(loanId, 1, 5000m, 4000m, status: EmiStatus.Paid);
        var overdue3 = BuildEmi(loanId, 3, 5000m, 4000m, status: EmiStatus.Overdue);
        var due2 = BuildEmi(loanId, 2, 5000m, 4000m, status: EmiStatus.Due);
        var loan = BuildLoan(loanId, paidE, overdue3, due2);

        _payments.Setup(p => p.GetByRazorpayPaymentIdAsync(It.IsAny<string>(), default)).ReturnsAsync((Payment?)null);
        _mandates.Setup(m => m.GetByRazorpaySubscriptionIdAsync("sub_1", default)).ReturnsAsync(mandate);
        _loans.Setup(l => l.GetByIdWithDetailsAsync(loanId, default)).ReturnsAsync(loan);
        _payments.Setup(p => p.GetNextPaymentNumberSequenceAsync(default)).ReturnsAsync(1);
        _payments.Setup(p => p.AddAsync(It.IsAny<Payment>(), default))
            .ReturnsAsync((Payment p, CancellationToken _) => p);

        var result = await Resolver().ResolveAsync("sub_1", "pay_x", 500_000, DateTime.UtcNow, null, default);

        result.Payment.EmiId.Should().Be(due2.Id);
        due2.Status.Should().Be(EmiStatus.Paid);
    }

    [Fact]
    public async Task Last_emi_charge_closes_the_loan()
    {
        var loanId = Guid.NewGuid();
        var mandate = ActiveMandate(loanId);
        var lastEmi = BuildEmi(loanId, 12, 100000m, 100000m, status: EmiStatus.Due);
        var loan = BuildLoan(loanId, lastEmi);
        loan.OutstandingPrincipal = 100000m;
        loan.OutstandingAmount = 100000m;
        mandate.MaxAmount = 100000m;

        _payments.Setup(p => p.GetByRazorpayPaymentIdAsync(It.IsAny<string>(), default)).ReturnsAsync((Payment?)null);
        _mandates.Setup(m => m.GetByRazorpaySubscriptionIdAsync("sub_1", default)).ReturnsAsync(mandate);
        _loans.Setup(l => l.GetByIdWithDetailsAsync(loanId, default)).ReturnsAsync(loan);
        _payments.Setup(p => p.GetNextPaymentNumberSequenceAsync(default)).ReturnsAsync(1);
        _payments.Setup(p => p.AddAsync(It.IsAny<Payment>(), default))
            .ReturnsAsync((Payment p, CancellationToken _) => p);

        var result = await Resolver().ResolveAsync("sub_1", "pay_x", 100_000_00, DateTime.UtcNow, null, default);

        result.Payment.Amount.Should().Be(100000m);
        loan.Status.Should().Be(LoanStatus.Closed);
        loan.OutstandingAmount.Should().Be(0m);
    }

    [Fact]
    public async Task Throws_when_amount_exceeds_mandate_cap()
    {
        var loanId = Guid.NewGuid();
        var mandate = ActiveMandate(loanId, cap: 1000m);
        var emi = BuildEmi(loanId, 1, 5000m, 4000m);
        var loan = BuildLoan(loanId, emi);

        _payments.Setup(p => p.GetByRazorpayPaymentIdAsync(It.IsAny<string>(), default)).ReturnsAsync((Payment?)null);
        _mandates.Setup(m => m.GetByRazorpaySubscriptionIdAsync("sub_1", default)).ReturnsAsync(mandate);
        _loans.Setup(l => l.GetByIdWithDetailsAsync(loanId, default)).ReturnsAsync(loan);
        _payments.Setup(p => p.GetNextPaymentNumberSequenceAsync(default)).ReturnsAsync(1);
        _payments.Setup(p => p.AddAsync(It.IsAny<Payment>(), default))
            .ReturnsAsync((Payment p, CancellationToken _) => p);

        var act = async () => await Resolver().ResolveAsync("sub_1", "pay_x", 500_000, DateTime.UtcNow, null, default);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*exceeds mandate cap*");
    }

    [Fact]
    public async Task Throws_on_negative_amount()
    {
        var act = async () => await Resolver().ResolveAsync("sub_1", "pay_x", -1, DateTime.UtcNow, null, default);
        await act.Should().ThrowAsync<ArgumentOutOfRangeException>();
    }

    [Fact]
    public async Task Throws_on_blank_subscription_id()
    {
        var act = async () => await Resolver().ResolveAsync("", "pay_x", 100, DateTime.UtcNow, null, default);
        await act.Should().ThrowAsync<ArgumentException>();
    }
}
