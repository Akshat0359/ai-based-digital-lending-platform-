using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Models;
using VelocityCredit.Application.Abstractions.Repositories.Admin;
using VelocityCredit.Application.Abstractions.Repositories.Lending;
using VelocityCredit.Application.Abstractions.Repositories.Payments;
using VelocityCredit.Application.Payments.Commands;
using VelocityCredit.Application.Payments.Handlers;
using VelocityCredit.Application.Payments.Queries;
using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.Entities.Identity;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Payments.Handlers;

/// <summary>
/// Tests for Phase 03 (Razorpay completion) query and command handlers.
/// </summary>
public class RazorpayCompletionHandlerTests
{
    private readonly Mock<IUnitOfWork> _uow = new();
    private readonly Mock<IAutoDebitMandateRepository> _mandates = new();
    private readonly Mock<IPaymentRepository> _payments = new();
    private readonly Mock<IRefundRepository> _refunds = new();
    private readonly Mock<IDisputeRepository> _disputes = new();
    private readonly Mock<ILoanRepository> _loans = new();
    private readonly Mock<IBorrowerRepository> _borrowers = new();
    private readonly Mock<IEmiRepository> _emis = new();
    private readonly Mock<IMerchantFundingLedgerRepository> _ledger = new();
    private readonly Mock<IRazorpayService> _rzp = new();
    private readonly Mock<ICurrentUser> _user = new();

    private readonly Guid _userId = Guid.NewGuid();
    private readonly Guid _borrowerId = Guid.NewGuid();
    private readonly Guid _loanId = Guid.NewGuid();

    public RazorpayCompletionHandlerTests()
    {
        _uow.SetupGet(u => u.AutoDebitMandates).Returns(_mandates.Object);
        _uow.SetupGet(u => u.Payments).Returns(_payments.Object);
        _uow.SetupGet(u => u.Refunds).Returns(_refunds.Object);
        _uow.SetupGet(u => u.Disputes).Returns(_disputes.Object);
        _uow.SetupGet(u => u.Loans).Returns(_loans.Object);
        _uow.SetupGet(u => u.Borrowers).Returns(_borrowers.Object);
        _uow.SetupGet(u => u.Emis).Returns(_emis.Object);
        _uow.SetupGet(u => u.MerchantFundingLedger).Returns(_ledger.Object);
        _user.SetupGet(c => c.UserId).Returns(_userId.ToString());
    }

    private Loan CreateLoan() => new()
    {
        Id = _loanId,
        BorrowerId = _borrowerId,
        LoanNumber = "L-1",
    };

    private Borrower CreateBorrower() => new()
    {
        Id = _borrowerId,
        UserId = _userId,
        FirstName = "Test", LastName = "User",
        Email = "x@y.z",
        DateOfBirth = new DateOnly(1990, 1, 1),
    };

    private static AutoDebitMandate CreateMandate(MandateStatus status, string? rzpSubId = "sub_1")
    {
        var m = new AutoDebitMandate
        {
            Id = Guid.NewGuid(),
            LoanId = Guid.NewGuid(),
            BorrowerId = Guid.NewGuid(),
            RazorpaySubscriptionId = rzpSubId,
            MaxAmount = 5000m,
        };
        // Set status via reflection of the auto-property since the entity exposes
        // setters; simplest path keeps the test honest about state.
        typeof(AutoDebitMandate).GetProperty(nameof(AutoDebitMandate.Status))!
            .SetValue(m, status);
        return m;
    }

    // ─────────────────────────── ResumeAutoDebitSetup ────────────────────────────

    [Fact]
    public async Task ResumeSetup_returns_failure_when_loan_not_found()
    {
        _loans.Setup(r => r.GetByIdAsync(_loanId, It.IsAny<CancellationToken>()))
              .ReturnsAsync((Loan?)null);

        var sut = new ResumeAutoDebitSetupCommandHandler(
            _uow.Object, _rzp.Object, _user.Object,
            NullLogger<ResumeAutoDebitSetupCommandHandler>.Instance);

        var r = await sut.Handle(new ResumeAutoDebitSetupCommand(_loanId), default);
        r.IsSuccess.Should().BeFalse();
        r.Error.Should().Contain("not found");
    }

    [Fact]
    public async Task ResumeSetup_returns_failure_when_borrower_owns_other_loan()
    {
        _loans.Setup(r => r.GetByIdAsync(_loanId, It.IsAny<CancellationToken>()))
              .ReturnsAsync(CreateLoan());
        _borrowers.Setup(r => r.GetByUserIdAsync(_userId, It.IsAny<CancellationToken>()))
                  .ReturnsAsync(new Borrower
                  {
                      Id = Guid.NewGuid(),
                      UserId = _userId,
                      FirstName = "Test", LastName = "User",
                      Email = "x@y.z",
                      DateOfBirth = new DateOnly(1990, 1, 1),
                  });

        var sut = new ResumeAutoDebitSetupCommandHandler(
            _uow.Object, _rzp.Object, _user.Object,
            NullLogger<ResumeAutoDebitSetupCommandHandler>.Instance);

        var r = await sut.Handle(new ResumeAutoDebitSetupCommand(_loanId), default);
        r.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task ResumeSetup_returns_failure_when_no_mandate()
    {
        _loans.Setup(r => r.GetByIdAsync(_loanId, It.IsAny<CancellationToken>()))
              .ReturnsAsync(CreateLoan());
        _borrowers.Setup(r => r.GetByUserIdAsync(_userId, It.IsAny<CancellationToken>()))
                  .ReturnsAsync(CreateBorrower());
        _mandates.Setup(r => r.GetLatestByLoanIdAsync(_loanId, It.IsAny<CancellationToken>()))
                 .ReturnsAsync((AutoDebitMandate?)null);

        var sut = new ResumeAutoDebitSetupCommandHandler(
            _uow.Object, _rzp.Object, _user.Object,
            NullLogger<ResumeAutoDebitSetupCommandHandler>.Instance);

        var r = await sut.Handle(new ResumeAutoDebitSetupCommand(_loanId), default);
        r.IsSuccess.Should().BeFalse();
        r.Error.Should().Contain("in progress");
    }

    [Fact]
    public async Task ResumeSetup_returns_active_subscription_id_when_already_active()
    {
        _loans.Setup(r => r.GetByIdAsync(_loanId, It.IsAny<CancellationToken>()))
              .ReturnsAsync(CreateLoan());
        _borrowers.Setup(r => r.GetByUserIdAsync(_userId, It.IsAny<CancellationToken>()))
                  .ReturnsAsync(CreateBorrower());

        var mandate = CreateMandate(MandateStatus.Active, "sub_active");
        _mandates.Setup(r => r.GetLatestByLoanIdAsync(_loanId, It.IsAny<CancellationToken>()))
                 .ReturnsAsync(mandate);

        var sut = new ResumeAutoDebitSetupCommandHandler(
            _uow.Object, _rzp.Object, _user.Object,
            NullLogger<ResumeAutoDebitSetupCommandHandler>.Instance);

        var r = await sut.Handle(new ResumeAutoDebitSetupCommand(_loanId), default);
        r.IsSuccess.Should().BeTrue();
        r.Value!.SubscriptionId.Should().Be("sub_active");
        r.Value.AuthorizationUrl.Should().BeEmpty();
        // No call to Razorpay should be made for an already-active mandate
        _rzp.Verify(x => x.GetSubscriptionAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Theory]
    [InlineData(MandateStatus.Cancelled)]
    [InlineData(MandateStatus.Expired)]
    [InlineData(MandateStatus.Paused)]
    public async Task ResumeSetup_returns_failure_for_unsupported_status(MandateStatus status)
    {
        _loans.Setup(r => r.GetByIdAsync(_loanId, It.IsAny<CancellationToken>()))
              .ReturnsAsync(CreateLoan());
        _borrowers.Setup(r => r.GetByUserIdAsync(_userId, It.IsAny<CancellationToken>()))
                  .ReturnsAsync(CreateBorrower());
        _mandates.Setup(r => r.GetLatestByLoanIdAsync(_loanId, It.IsAny<CancellationToken>()))
                 .ReturnsAsync(CreateMandate(status));

        var sut = new ResumeAutoDebitSetupCommandHandler(
            _uow.Object, _rzp.Object, _user.Object,
            NullLogger<ResumeAutoDebitSetupCommandHandler>.Instance);

        var r = await sut.Handle(new ResumeAutoDebitSetupCommand(_loanId), default);
        r.IsSuccess.Should().BeFalse();
        r.Error.Should().Contain(status.ToString());
    }

    [Theory]
    [InlineData(MandateStatus.Created)]
    [InlineData(MandateStatus.Authenticated)]
    public async Task ResumeSetup_returns_short_url_from_razorpay(MandateStatus status)
    {
        _loans.Setup(r => r.GetByIdAsync(_loanId, It.IsAny<CancellationToken>()))
              .ReturnsAsync(CreateLoan());
        _borrowers.Setup(r => r.GetByUserIdAsync(_userId, It.IsAny<CancellationToken>()))
                  .ReturnsAsync(CreateBorrower());
        _mandates.Setup(r => r.GetLatestByLoanIdAsync(_loanId, It.IsAny<CancellationToken>()))
                 .ReturnsAsync(CreateMandate(status, "sub_pending"));

        _rzp.Setup(x => x.GetSubscriptionAsync("sub_pending", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RazorpaySubscriptionResult(
                "sub_pending", "cust_1", "created", "https://rzp.test/sub/pending"));

        var sut = new ResumeAutoDebitSetupCommandHandler(
            _uow.Object, _rzp.Object, _user.Object,
            NullLogger<ResumeAutoDebitSetupCommandHandler>.Instance);

        var r = await sut.Handle(new ResumeAutoDebitSetupCommand(_loanId), default);
        r.IsSuccess.Should().BeTrue();
        r.Value!.SubscriptionId.Should().Be("sub_pending");
        r.Value.AuthorizationUrl.Should().Be("https://rzp.test/sub/pending");
        _rzp.Verify(x => x.CreateSubscriptionAsync(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task ResumeSetup_returns_failure_when_subscription_id_missing()
    {
        _loans.Setup(r => r.GetByIdAsync(_loanId, It.IsAny<CancellationToken>()))
              .ReturnsAsync(CreateLoan());
        _borrowers.Setup(r => r.GetByUserIdAsync(_userId, It.IsAny<CancellationToken>()))
                  .ReturnsAsync(CreateBorrower());
        _mandates.Setup(r => r.GetLatestByLoanIdAsync(_loanId, It.IsAny<CancellationToken>()))
                 .ReturnsAsync(CreateMandate(MandateStatus.Created, rzpSubId: null));

        var sut = new ResumeAutoDebitSetupCommandHandler(
            _uow.Object, _rzp.Object, _user.Object,
            NullLogger<ResumeAutoDebitSetupCommandHandler>.Instance);

        var r = await sut.Handle(new ResumeAutoDebitSetupCommand(_loanId), default);
        r.IsSuccess.Should().BeFalse();
        r.Error.Should().Contain("Razorpay subscription id");
    }

    // ─────────────────────────── RecordFundingTopUp ──────────────────────────────

    [Fact]
    public async Task RecordTopUp_rejects_zero_amount()
    {
        var sut = new RecordFundingTopUpCommandHandler(
            _uow.Object, _user.Object,
            NullLogger<RecordFundingTopUpCommandHandler>.Instance);

        var r = await sut.Handle(
            new RecordFundingTopUpCommand(DateTime.UtcNow, 0m, "wire", null, null), default);
        r.IsSuccess.Should().BeFalse();
        r.Error.Should().Contain("greater than 0");
    }

    [Fact]
    public async Task RecordTopUp_rejects_blank_source()
    {
        var sut = new RecordFundingTopUpCommandHandler(
            _uow.Object, _user.Object,
            NullLogger<RecordFundingTopUpCommandHandler>.Instance);

        var r = await sut.Handle(
            new RecordFundingTopUpCommand(DateTime.UtcNow, 100m, "  ", null, null), default);
        r.IsSuccess.Should().BeFalse();
        r.Error.Should().Contain("Source is required");
    }

    [Fact]
    public async Task RecordTopUp_rejects_future_dates()
    {
        var sut = new RecordFundingTopUpCommandHandler(
            _uow.Object, _user.Object,
            NullLogger<RecordFundingTopUpCommandHandler>.Instance);

        var r = await sut.Handle(
            new RecordFundingTopUpCommand(DateTime.UtcNow.AddDays(1), 100m, "wire", null, null),
            default);
        r.IsSuccess.Should().BeFalse();
        r.Error.Should().Contain("future");
    }

    [Fact]
    public async Task RecordTopUp_returns_existing_row_on_duplicate_reference()
    {
        var existing = MerchantFundingLedger.RecordTopUp(
            DateTime.UtcNow, 50000m, "wire", "UTR-1", null);
        _ledger.Setup(r => r.GetByReferenceAsync("wire", "UTR-1", It.IsAny<CancellationToken>()))
               .ReturnsAsync(existing);

        var sut = new RecordFundingTopUpCommandHandler(
            _uow.Object, _user.Object,
            NullLogger<RecordFundingTopUpCommandHandler>.Instance);

        var r = await sut.Handle(
            new RecordFundingTopUpCommand(DateTime.UtcNow, 50000m, "wire", "UTR-1", null), default);
        r.IsSuccess.Should().BeTrue();
        r.Value!.Id.Should().Be(existing.Id);
        // No insert when a duplicate reference exists.
        _ledger.Verify(l => l.AddAsync(It.IsAny<MerchantFundingLedger>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task RecordTopUp_inserts_row_and_saves()
    {
        _ledger.Setup(r => r.GetByReferenceAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
               .ReturnsAsync((MerchantFundingLedger?)null);
        _ledger.Setup(r => r.AddAsync(It.IsAny<MerchantFundingLedger>(), It.IsAny<CancellationToken>()))
               .ReturnsAsync((MerchantFundingLedger e, CancellationToken _) => e);

        var sut = new RecordFundingTopUpCommandHandler(
            _uow.Object, _user.Object,
            NullLogger<RecordFundingTopUpCommandHandler>.Instance);

        var r = await sut.Handle(
            new RecordFundingTopUpCommand(DateTime.UtcNow, 25000m, "upi", "TXN-9", "Manual top-up"),
            default);
        r.IsSuccess.Should().BeTrue();
        r.Value!.Amount.Should().Be(25000m);
        r.Value.Direction.Should().Be(FundingDirection.TopUp);
        _uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // ─────────────────────────── GetFundingBalance ──────────────────────────────

    [Fact]
    public async Task GetBalance_returns_runway_floor()
    {
        _rzp.Setup(x => x.GetMerchantBalanceAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RazorpayBalanceSnapshot(700_000m, "INR", DateTime.UtcNow));
        _ledger.Setup(l => l.SumAmountAsync(
                FundingDirection.Disbursement, It.IsAny<DateTime>(), It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()))
               .ReturnsAsync((FundingDirection? d, DateTime f, DateTime t, CancellationToken _) =>
               {
                   var span = (t - f).TotalDays;
                   return span > 20 ? 600_000m : 70_000m; // 30-day vs 7-day buckets
               });
        _ledger.Setup(l => l.SumAmountAsync(
                FundingDirection.TopUp, It.IsAny<DateTime>(), It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()))
               .ReturnsAsync(800_000m);

        var sut = new GetFundingBalanceQueryHandler(
            _uow.Object, _rzp.Object, _user.Object,
            NullLogger<GetFundingBalanceQueryHandler>.Instance);

        var r = await sut.Handle(new GetFundingBalanceQuery(), default);
        r.IsSuccess.Should().BeTrue();
        r.Value!.CurrentBalance.Should().Be(700_000m);
        r.Value.Disbursed30Days.Should().Be(600_000m);
        r.Value.ToppedUp30Days.Should().Be(800_000m);
        r.Value.SevenDayAverageDisbursement.Should().Be(10_000m);
        // 700000 / 10000 = 70 days
        r.Value.ProjectedRunwayDays.Should().Be(70);
    }

    [Fact]
    public async Task GetBalance_handles_zero_disbursement_with_null_runway()
    {
        _rzp.Setup(x => x.GetMerchantBalanceAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RazorpayBalanceSnapshot(100_000m, "INR", DateTime.UtcNow));
        _ledger.Setup(l => l.SumAmountAsync(
                It.IsAny<FundingDirection?>(), It.IsAny<DateTime>(), It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()))
               .ReturnsAsync(0m);

        var sut = new GetFundingBalanceQueryHandler(
            _uow.Object, _rzp.Object, _user.Object,
            NullLogger<GetFundingBalanceQueryHandler>.Instance);

        var r = await sut.Handle(new GetFundingBalanceQuery(), default);
        r.IsSuccess.Should().BeTrue();
        r.Value!.ProjectedRunwayDays.Should().BeNull();
        r.Value.SevenDayAverageDisbursement.Should().Be(0m);
    }

    [Fact]
    public async Task GetBalance_falls_back_to_ledger_snapshot_on_razorpay_error()
    {
        _rzp.Setup(x => x.GetMerchantBalanceAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("rzp down"));
        _ledger.Setup(l => l.GetLatestBalanceAsync(It.IsAny<CancellationToken>()))
               .ReturnsAsync(50_000m);
        _ledger.Setup(l => l.SumAmountAsync(
                It.IsAny<FundingDirection?>(), It.IsAny<DateTime>(), It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()))
               .ReturnsAsync(0m);

        var sut = new GetFundingBalanceQueryHandler(
            _uow.Object, _rzp.Object, _user.Object,
            NullLogger<GetFundingBalanceQueryHandler>.Instance);

        var r = await sut.Handle(new GetFundingBalanceQuery(), default);
        r.IsSuccess.Should().BeTrue();
        r.Value!.CurrentBalance.Should().Be(50_000m);
    }

    // ─────────────────────────── GetRazorpaySettings ─────────────────────────────

    [Fact]
    public async Task GetSettings_masks_key_id_and_redacts_secret()
    {
        _rzp.SetupGet(x => x.Mode).Returns(RazorpayMode.Sandbox);
        _rzp.SetupGet(x => x.KeyId).Returns("rzp_test_abcdef1234");
        _rzp.SetupGet(x => x.DefaultSubscriptionPlanId).Returns("plan_xyz");

        var view = new Mock<IRazorpayOptionsView>();
        view.SetupGet(v => v.Snapshot).Returns(new RazorpayOptionsSnapshot(
            BaseUrl: "https://api.razorpay.com/v1/",
            WebhookSecret: "whsec_test_supersecret_value",
            EnableDisbursementPollingFallback: true,
            AutoFetchSettlements: false,
            WebhookIpAllowListCount: 3,
            DisbursementSafetyBufferRupees: 10_000m,
            RefundDualApprovalThresholdRupees: 50_000m));

        var sut = new GetRazorpaySettingsQueryHandler(
            _rzp.Object, view.Object, _user.Object,
            NullLogger<GetRazorpaySettingsQueryHandler>.Instance);

        var r = await sut.Handle(new GetRazorpaySettingsQuery(), default);
        r.IsSuccess.Should().BeTrue();

        r.Value!.KeyIdMasked.Should().StartWith("rzp_test_").And.EndWith("1234");
        r.Value.KeyIdMasked.Should().NotContain("abcdef");
        r.Value.WebhookSecretFingerprint.Should().HaveLength(8);
        r.Value.WebhookSecretFingerprint.Should().NotBe("unconfigured");
        r.Value.WebhookSecretFingerprint.Should().NotContain("supersecret");
        r.Value.DefaultSubscriptionPlanIdConfigured.Should().BeTrue();
        r.Value.WebhookIpAllowListCount.Should().Be(3);
        r.Value.AutoFetchSettlements.Should().BeFalse();
    }

    [Fact]
    public async Task GetSettings_reports_unconfigured_for_blank_webhook_secret()
    {
        _rzp.SetupGet(x => x.Mode).Returns(RazorpayMode.Mock);
        _rzp.SetupGet(x => x.KeyId).Returns(string.Empty);
        _rzp.SetupGet(x => x.DefaultSubscriptionPlanId).Returns(string.Empty);

        var view = new Mock<IRazorpayOptionsView>();
        view.SetupGet(v => v.Snapshot).Returns(new RazorpayOptionsSnapshot(
            BaseUrl: "https://api.razorpay.com/v1/",
            WebhookSecret: string.Empty,
            EnableDisbursementPollingFallback: true,
            AutoFetchSettlements: false,
            WebhookIpAllowListCount: 0,
            DisbursementSafetyBufferRupees: 5000m,
            RefundDualApprovalThresholdRupees: 50_000m));

        var sut = new GetRazorpaySettingsQueryHandler(
            _rzp.Object, view.Object, _user.Object,
            NullLogger<GetRazorpaySettingsQueryHandler>.Instance);

        var r = await sut.Handle(new GetRazorpaySettingsQuery(), default);
        r.IsSuccess.Should().BeTrue();
        r.Value!.WebhookSecretFingerprint.Should().Be("unconfigured");
        r.Value.DefaultSubscriptionPlanIdConfigured.Should().BeFalse();
        r.Value.KeyIdMasked.Should().BeEmpty();
    }

    // ─────────────────────────── ListReconciliationLanes ─────────────────────────

    [Fact]
    public async Task Lanes_returns_three_canonical_codes()
    {
        var sut = new ListReconciliationLanesQueryHandler(
            _user.Object, NullLogger<ListReconciliationLanesQueryHandler>.Instance);

        var r = await sut.Handle(new ListReconciliationLanesQuery(), default);
        r.IsSuccess.Should().BeTrue();
        r.Value!.Should().HaveCount(3);
        r.Value.Select(l => l.Code).Should().BeEquivalentTo("Payments", "Disbursements", "Refunds");
    }

    // ─────────────────────────── GetAutoDebitCharges ─────────────────────────────

    [Fact]
    public async Task GetCharges_resolves_emi_installment_numbers()
    {
        _loans.Setup(r => r.GetByIdAsync(_loanId, It.IsAny<CancellationToken>()))
              .ReturnsAsync(CreateLoan());
        _borrowers.Setup(r => r.GetByUserIdAsync(_userId, It.IsAny<CancellationToken>()))
                  .ReturnsAsync(CreateBorrower());

        var emiId = Guid.NewGuid();
        var payment = new Payment
        {
            Id = Guid.NewGuid(),
            PaymentNumber = "PAY-1",
            LoanId = _loanId,
            EmiId = emiId,
            Amount = 1000m,
            PaymentType = PaymentType.AutoDebit,
            Status = PaymentStatus.Captured,
            CapturedAt = DateTime.UtcNow,
        };

        _payments.Setup(r => r.GetByLoanIdAndTypeAsync(
                _loanId, PaymentType.AutoDebit, 1, 20, It.IsAny<CancellationToken>()))
                 .ReturnsAsync(((IReadOnlyList<Payment>)new[] { payment }, 1));

        _emis.Setup(r => r.GetByLoanIdAsync(_loanId, It.IsAny<CancellationToken>()))
             .ReturnsAsync(new[]
             {
                 new Emi { Id = emiId, LoanId = _loanId, InstallmentNumber = 7, DueDate = new DateOnly(2026, 1, 1), TotalAmount = 1000m, PrincipalComponent = 1000m, InterestComponent = 0m, RemainingBalance = 0m },
             });

        var sut = new GetAutoDebitChargesQueryHandler(
            _uow.Object, _user.Object,
            NullLogger<GetAutoDebitChargesQueryHandler>.Instance);

        var r = await sut.Handle(new GetAutoDebitChargesQuery(_loanId, 1, 20), default);
        r.IsSuccess.Should().BeTrue();
        r.Value!.Items.Single().InstallmentNumber.Should().Be(7);
    }

    [Fact]
    public async Task GetCharges_returns_failure_when_loan_belongs_to_other_borrower()
    {
        _loans.Setup(r => r.GetByIdAsync(_loanId, It.IsAny<CancellationToken>()))
              .ReturnsAsync(CreateLoan());
        _borrowers.Setup(r => r.GetByUserIdAsync(_userId, It.IsAny<CancellationToken>()))
                  .ReturnsAsync(new Borrower
                  {
                      Id = Guid.NewGuid(),
                      UserId = _userId,
                      FirstName = "Test", LastName = "User",
                      Email = "x@y.z",
                      DateOfBirth = new DateOnly(1990, 1, 1),
                  });

        var sut = new GetAutoDebitChargesQueryHandler(
            _uow.Object, _user.Object,
            NullLogger<GetAutoDebitChargesQueryHandler>.Instance);

        var r = await sut.Handle(new GetAutoDebitChargesQuery(_loanId, 1, 20), default);
        r.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task GetCharges_clamps_pageSize_above_100()
    {
        _loans.Setup(r => r.GetByIdAsync(_loanId, It.IsAny<CancellationToken>()))
              .ReturnsAsync(CreateLoan());
        _borrowers.Setup(r => r.GetByUserIdAsync(_userId, It.IsAny<CancellationToken>()))
                  .ReturnsAsync(CreateBorrower());

        _payments.Setup(r => r.GetByLoanIdAndTypeAsync(
                _loanId, PaymentType.AutoDebit, 1, 100, It.IsAny<CancellationToken>()))
                 .ReturnsAsync(((IReadOnlyList<Payment>)Array.Empty<Payment>(), 0))
                 .Verifiable();
        _emis.Setup(r => r.GetByLoanIdAsync(_loanId, It.IsAny<CancellationToken>()))
             .ReturnsAsync(Array.Empty<Emi>());

        var sut = new GetAutoDebitChargesQueryHandler(
            _uow.Object, _user.Object,
            NullLogger<GetAutoDebitChargesQueryHandler>.Instance);

        var r = await sut.Handle(new GetAutoDebitChargesQuery(_loanId, 0, 9999), default);
        r.IsSuccess.Should().BeTrue();
        r.Value!.PageSize.Should().Be(100);
        r.Value.PageNumber.Should().Be(1);
        _payments.Verify();
    }
}
