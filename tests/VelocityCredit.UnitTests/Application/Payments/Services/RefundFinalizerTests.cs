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
using VelocityCredit.Domain.ValueObjects;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Payments.Services;

/// <summary>
/// Tests for the shared <see cref="RefundFinalizer"/> used by both the
/// <c>refund.processed</c> webhook handler and <c>RefundReconcileJob</c>.
/// </summary>
public class RefundFinalizerTests
{
    private readonly Mock<IUnitOfWork> _uow = new();
    private readonly Mock<IPaymentRepository> _payments = new();
    private readonly Mock<ILoanRepository> _loans = new();

    public RefundFinalizerTests()
    {
        _uow.SetupGet(u => u.Payments).Returns(_payments.Object);
        _uow.SetupGet(u => u.Loans).Returns(_loans.Object);
    }

    private RefundFinalizer Sut() => new(_uow.Object, NullLogger<RefundFinalizer>.Instance);

    private static Payment CapturedPayment(decimal amount = 5000m,
        Guid? emiId = null, PaymentType type = PaymentType.EmiPayment) => new()
        {
            Id = Guid.NewGuid(),
            LoanId = Guid.NewGuid(),
            BorrowerId = Guid.NewGuid(),
            EmiId = emiId,
            Amount = amount,
            Currency = "INR",
            PaymentType = type,
            Status = PaymentStatus.Captured,
            RazorpayPaymentId = "pay_" + Guid.NewGuid().ToString("N")[..6],
        };

    [Fact]
    public async Task ApplyAsync_marks_payment_partially_refunded()
    {
        var payment = CapturedPayment(5000m);
        var refund = payment.CreateRefund(2000m, "x", Guid.Empty, DateTime.UtcNow);
        refund.MarkPending("rfnd_1");
        refund.MarkProcessed("rfnd_1", DateTime.UtcNow);
        _payments.Setup(r => r.GetByIdAsync(payment.Id, default)).ReturnsAsync(payment);

        var ok = await Sut().ApplyAsync(refund);
        ok.Should().BeTrue();
        payment.Status.Should().Be(PaymentStatus.PartiallyRefunded);
    }

    [Fact]
    public async Task ApplyAsync_full_refund_marks_payment_refunded()
    {
        var payment = CapturedPayment(5000m);
        var refund = payment.CreateRefund(5000m, "x", Guid.Empty, DateTime.UtcNow);
        refund.MarkPending("rfnd_1");
        refund.MarkProcessed("rfnd_1", DateTime.UtcNow);
        _payments.Setup(r => r.GetByIdAsync(payment.Id, default)).ReturnsAsync(payment);

        var ok = await Sut().ApplyAsync(refund);
        ok.Should().BeTrue();
        payment.Status.Should().Be(PaymentStatus.Refunded);
    }

    [Fact]
    public async Task ApplyAsync_emi_payment_reverses_emi_and_loan()
    {
        var emiId = Guid.NewGuid();
        var loanId = Guid.NewGuid();
        var payment = CapturedPayment(5000m, emiId, PaymentType.AutoDebit);
        payment.LoanId = loanId;
        var refund = payment.CreateRefund(5000m, "x", Guid.Empty, DateTime.UtcNow);
        refund.MarkPending("rfnd_1");
        refund.MarkProcessed("rfnd_1", DateTime.UtcNow);
        _payments.Setup(r => r.GetByIdAsync(payment.Id, default)).ReturnsAsync(payment);

        var emi = new Emi
        {
            Id = emiId, LoanId = loanId, InstallmentNumber = 1,
            DueDate = DateOnly.FromDateTime(DateTime.UtcNow),
            TotalAmount = 5000m, PrincipalComponent = 4000m, InterestComponent = 1000m,
            RemainingBalance = 0m, Status = EmiStatus.Paid,
            PaidAmount = 5000m, PaidAt = DateTime.UtcNow,
        };
        var loan = new Loan
        {
            Id = loanId, LoanNumber = "L", BorrowerId = Guid.NewGuid(), LoanProductId = Guid.NewGuid(),
            PrincipalAmount = 100000m, EmiAmount = 5000m, TenureMonths = 12,
            OutstandingPrincipal = 96000m, OutstandingAmount = 95000m,
            Status = LoanStatus.Active, PaidEmiCount = 1,
        };
        loan.Emis.Add(emi);
        _loans.Setup(r => r.GetByIdWithDetailsAsync(loanId, default)).ReturnsAsync(loan);

        await Sut().ApplyAsync(refund);

        emi.Status.Should().Be(EmiStatus.Due);
        emi.PaidAmount.Should().Be(0m);
        loan.OutstandingPrincipal.Should().Be(100000m);
        loan.PaidEmiCount.Should().Be(0);
    }

    [Fact]
    public async Task ApplyAsync_does_not_mutate_emi_or_loan_when_loan_already_closed()
    {
        // Phase 02 §13.4 — refunding an EMI on a Closed loan would otherwise
        // leave the loan inconsistent (Closed but OutstandingPrincipal > 0).
        var emiId = Guid.NewGuid();
        var loanId = Guid.NewGuid();
        var payment = CapturedPayment(5000m, emiId, PaymentType.EmiPayment);
        payment.LoanId = loanId;
        var refund = payment.CreateRefund(5000m, "x", Guid.Empty, DateTime.UtcNow);
        refund.MarkPending("rfnd_1");
        refund.MarkProcessed("rfnd_1", DateTime.UtcNow);
        _payments.Setup(r => r.GetByIdAsync(payment.Id, default)).ReturnsAsync(payment);

        var emi = new Emi
        {
            Id = emiId, LoanId = loanId, InstallmentNumber = 12,
            DueDate = DateOnly.FromDateTime(DateTime.UtcNow),
            TotalAmount = 5000m, PrincipalComponent = 4000m, InterestComponent = 1000m,
            RemainingBalance = 0m, Status = EmiStatus.Paid,
            PaidAmount = 5000m, PaidAt = DateTime.UtcNow,
        };
        var loan = new Loan
        {
            Id = loanId, LoanNumber = "L", BorrowerId = Guid.NewGuid(), LoanProductId = Guid.NewGuid(),
            PrincipalAmount = 100000m, EmiAmount = 5000m, TenureMonths = 12,
            OutstandingPrincipal = 0m, OutstandingAmount = 0m,
            Status = LoanStatus.Closed, PaidEmiCount = 12,
            ClosedAt = DateTime.UtcNow, ClosureType = LoanClosureType.FullPayment,
        };
        loan.Emis.Add(emi);
        _loans.Setup(r => r.GetByIdWithDetailsAsync(loanId, default)).ReturnsAsync(loan);

        await Sut().ApplyAsync(refund);

        // Loan / EMI must be left untouched.
        emi.Status.Should().Be(EmiStatus.Paid);
        emi.PaidAmount.Should().Be(5000m);
        loan.OutstandingPrincipal.Should().Be(0m);
        loan.OutstandingAmount.Should().Be(0m);
        loan.Status.Should().Be(LoanStatus.Closed);
        loan.PaidEmiCount.Should().Be(12);
        // Payment-level refund still recorded.
        payment.Status.Should().Be(PaymentStatus.Refunded);
    }

    [Fact]
    public async Task ApplyAsync_returns_false_when_payment_missing()
    {
        var payment = CapturedPayment(5000m);
        var refund = payment.CreateRefund(5000m, "x", Guid.Empty, DateTime.UtcNow);
        refund.MarkPending("rfnd_1");
        refund.MarkProcessed("rfnd_1", DateTime.UtcNow);
        _payments.Setup(r => r.GetByIdAsync(payment.Id, default)).ReturnsAsync((Payment?)null);

        var ok = await Sut().ApplyAsync(refund);
        ok.Should().BeFalse();
    }

    [Fact]
    public async Task ApplyAsync_throws_if_refund_not_processed()
    {
        var payment = CapturedPayment(5000m);
        var refund = payment.CreateRefund(5000m, "x", Guid.Empty, DateTime.UtcNow);
        // Status remains Initiated.

        var act = async () => await Sut().ApplyAsync(refund);
        await act.Should().ThrowAsync<InvalidOperationException>();
    }
}
