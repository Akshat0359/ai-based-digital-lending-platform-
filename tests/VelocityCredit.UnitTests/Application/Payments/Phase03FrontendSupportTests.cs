using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Repositories.Lending;
using VelocityCredit.Application.Abstractions.Repositories.Payments;
using VelocityCredit.Application.Payments.Handlers;
using VelocityCredit.Application.Payments.Queries;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;
using VelocityCredit.SharedKernel.Constants;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Payments;

/// <summary>
/// Tests for Phase 03 §22.4 / §23.7 — the <c>Source</c> field added to
/// <c>DisbursementTransferDto</c> must round-trip through the
/// <see cref="GetDisbursementStatusQueryHandler"/> mapping so the borrower
/// disbursement page and admin disbursement detail can render the
/// "Webhook vs Polling" indicator. Also tests for §22.5 / WS-5 borrower
/// tenancy enforcement on <see cref="GetPaymentRefundsQueryHandler"/>.
/// </summary>
public sealed class Phase03FrontendSupportTests
{
    private readonly Mock<IUnitOfWork> _uow = new();
    private readonly Mock<IDisbursementTransferRepository> _transfers = new();
    private readonly Mock<IPaymentRepository> _payments = new();
    private readonly Mock<IRefundRepository> _refunds = new();
    private readonly Mock<ILoanRepository> _loans = new();
    private readonly Mock<IBorrowerRepository> _borrowers = new();
    private readonly Mock<ICurrentUser> _user = new();
    private readonly Guid _userId = Guid.NewGuid();
    private readonly Guid _loanId = Guid.NewGuid();
    private readonly Guid _borrowerId = Guid.NewGuid();

    public Phase03FrontendSupportTests()
    {
        _uow.SetupGet(u => u.DisbursementTransfers).Returns(_transfers.Object);
        _uow.SetupGet(u => u.Payments).Returns(_payments.Object);
        _uow.SetupGet(u => u.Refunds).Returns(_refunds.Object);
        _uow.SetupGet(u => u.Loans).Returns(_loans.Object);
        _uow.SetupGet(u => u.Borrowers).Returns(_borrowers.Object);
        _user.SetupGet(c => c.UserId).Returns(_userId.ToString());
    }

    private GetDisbursementStatusQueryHandler CreateSut() =>
        new(_uow.Object, _user.Object,
            NullLogger<GetDisbursementStatusQueryHandler>.Instance);

    private GetPaymentRefundsQueryHandler CreateRefundsSut() =>
        new(_uow.Object, _user.Object,
            NullLogger<GetPaymentRefundsQueryHandler>.Instance);

    private static DisbursementTransfer CreateTransfer(DisbursementSource source) => new()
    {
        Id = Guid.NewGuid(),
        LoanId = Guid.NewGuid(),
        BorrowerId = Guid.NewGuid(),
        Amount = 100_000m,
        Status = DisbursementStatus.Completed,
        BeneficiaryName = "Acme",
        BeneficiaryAccountNumber = "012345678901",
        BeneficiaryIfsc = "HDFC0000001",
        InitiatedAt = DateTime.UtcNow,
        InitiatedBy = "admin",
        Source = source,
    };

    [Fact]
    public async Task GetDisbursementStatus_propagates_Webhook_source()
    {
        _transfers.Setup(r => r.GetByLoanIdAsync(_loanId, It.IsAny<CancellationToken>()))
                  .ReturnsAsync(CreateTransfer(DisbursementSource.Webhook));

        var result = await CreateSut().Handle(new GetDisbursementStatusQuery(_loanId), default);

        result.IsSuccess.Should().BeTrue();
        result.Value!.Source.Should().Be(DisbursementSource.Webhook);
    }

    [Fact]
    public async Task GetDisbursementStatus_propagates_Polling_source()
    {
        _transfers.Setup(r => r.GetByLoanIdAsync(_loanId, It.IsAny<CancellationToken>()))
                  .ReturnsAsync(CreateTransfer(DisbursementSource.Polling));

        var result = await CreateSut().Handle(new GetDisbursementStatusQuery(_loanId), default);

        result.IsSuccess.Should().BeTrue();
        result.Value!.Source.Should().Be(DisbursementSource.Polling);
    }

    [Fact]
    public async Task GetDisbursementStatus_returns_failure_when_no_transfer()
    {
        _transfers.Setup(r => r.GetByLoanIdAsync(_loanId, It.IsAny<CancellationToken>()))
                  .ReturnsAsync((DisbursementTransfer?)null);

        var result = await CreateSut().Handle(new GetDisbursementStatusQuery(_loanId), default);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("not found");
    }

    // ───────────────────────── GetPaymentRefunds tenancy (Phase 03 §22.5) ─────────────────────────

    private Payment CreatePayment(Guid loanId, Guid id) => new()
    {
        Id = id,
        LoanId = loanId,
        BorrowerId = _borrowerId,
        Amount = 1000m,
        Status = PaymentStatus.Captured,
        PaymentNumber = "P-1",
    };

    private static Loan CreateLoan(Guid id, Guid borrowerId) => new()
    {
        Id = id,
        BorrowerId = borrowerId,
        LoanNumber = "L-1",
    };

    private static Borrower CreateBorrower(Guid id, Guid userId) => new()
    {
        Id = id,
        UserId = userId,
        FirstName = "T", LastName = "U",
        Email = "x@y.z",
        DateOfBirth = new DateOnly(1990, 1, 1),
    };

    [Fact]
    public async Task GetPaymentRefunds_returns_NotFound_when_payment_belongs_to_other_borrower()
    {
        // Setup: payment exists, but its loan is owned by a *different* borrower
        // than the calling user. Without ownership enforcement, the borrower
        // could enumerate other borrowers' refunds.
        var paymentId = Guid.NewGuid();
        var loanId = Guid.NewGuid();
        var otherBorrowerId = Guid.NewGuid();
        _user.Setup(u => u.IsInRole(It.IsAny<string>())).Returns(false);
        _payments.Setup(r => r.GetByIdAsync(paymentId, It.IsAny<CancellationToken>()))
                 .ReturnsAsync(new Payment
                 {
                     Id = paymentId, LoanId = loanId, BorrowerId = otherBorrowerId,
                     Amount = 1m, Status = PaymentStatus.Captured, PaymentNumber = "P-X"
                 });
        _loans.Setup(r => r.GetByIdAsync(loanId, It.IsAny<CancellationToken>()))
              .ReturnsAsync(CreateLoan(loanId, otherBorrowerId));
        _borrowers.Setup(r => r.GetByUserIdAsync(_userId, It.IsAny<CancellationToken>()))
                  .ReturnsAsync(CreateBorrower(_borrowerId, _userId));

        var result = await CreateRefundsSut().Handle(new GetPaymentRefundsQuery(paymentId), default);

        result.IsSuccess.Should().BeFalse();
        // Same opaque error as missing-payment so the endpoint cannot be used
        // as an existence oracle.
        result.Error.Should().Contain("not found");
        // Refund repo must never be hit for someone else's payment.
        _refunds.Verify(r => r.GetByPaymentIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GetPaymentRefunds_returns_refunds_for_owned_payment()
    {
        var paymentId = Guid.NewGuid();
        var loanId = Guid.NewGuid();
        _user.Setup(u => u.IsInRole(It.IsAny<string>())).Returns(false);
        _payments.Setup(r => r.GetByIdAsync(paymentId, It.IsAny<CancellationToken>()))
                 .ReturnsAsync(CreatePayment(loanId, paymentId));
        _loans.Setup(r => r.GetByIdAsync(loanId, It.IsAny<CancellationToken>()))
              .ReturnsAsync(CreateLoan(loanId, _borrowerId));
        _borrowers.Setup(r => r.GetByUserIdAsync(_userId, It.IsAny<CancellationToken>()))
                  .ReturnsAsync(CreateBorrower(_borrowerId, _userId));
        _refunds.Setup(r => r.GetByPaymentIdAsync(paymentId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new List<Refund>
                {
                    new()
                    {
                        Id = Guid.NewGuid(), PaymentId = paymentId, Amount = 100m,
                        Reason = "Goodwill", Status = RefundStatus.Processed,
                        InitiatedAt = DateTime.UtcNow,
                    }
                });

        var result = await CreateRefundsSut().Handle(new GetPaymentRefundsQuery(paymentId), default);

        result.IsSuccess.Should().BeTrue();
        result.Value!.Should().HaveCount(1);
    }

    [Fact]
    public async Task GetPaymentRefunds_bypasses_tenancy_check_for_admin()
    {
        // Admin callers (AdminPaymentsController) must be able to read any
        // payment's refunds without owning the payment's loan.
        var paymentId = Guid.NewGuid();
        var loanId = Guid.NewGuid();
        var otherBorrowerId = Guid.NewGuid();
        _user.Setup(u => u.IsInRole(RoleNames.Administrator)).Returns(true);
        _user.Setup(u => u.IsInRole(It.Is<string>(s => s != RoleNames.Administrator))).Returns(false);

        _payments.Setup(r => r.GetByIdAsync(paymentId, It.IsAny<CancellationToken>()))
                 .ReturnsAsync(new Payment
                 {
                     Id = paymentId, LoanId = loanId, BorrowerId = otherBorrowerId,
                     Amount = 1m, Status = PaymentStatus.Captured, PaymentNumber = "P-A"
                 });
        _refunds.Setup(r => r.GetByPaymentIdAsync(paymentId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new List<Refund>());

        var result = await CreateRefundsSut().Handle(new GetPaymentRefundsQuery(paymentId), default);

        result.IsSuccess.Should().BeTrue();
        // Loan + borrower should not be loaded for admin path.
        _loans.Verify(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        _borrowers.Verify(r => r.GetByUserIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GetPaymentRefunds_returns_NotFound_when_payment_missing()
    {
        var paymentId = Guid.NewGuid();
        _user.Setup(u => u.IsInRole(It.IsAny<string>())).Returns(false);
        _payments.Setup(r => r.GetByIdAsync(paymentId, It.IsAny<CancellationToken>()))
                 .ReturnsAsync((Payment?)null);

        var result = await CreateRefundsSut().Handle(new GetPaymentRefundsQuery(paymentId), default);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("not found");
    }
}
