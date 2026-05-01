using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Repositories.Lending;
using VelocityCredit.Application.Abstractions.Repositories.Payments;
using VelocityCredit.Application.Payments.WebhookHandlers;
using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Domain.ValueObjects;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Payments.WebhookHandlers;

/// <summary>Tests for the 3 refund handlers (Phase 02 §13).</summary>
public class RefundHandlersTests
{
    private readonly Mock<IUnitOfWork> _uow = new();
    private readonly Mock<IRefundRepository> _refunds = new();
    private readonly Mock<IPaymentRepository> _payments = new();
    private readonly Mock<ILoanRepository> _loans = new();

    public RefundHandlersTests()
    {
        _uow.SetupGet(u => u.Refunds).Returns(_refunds.Object);
        _uow.SetupGet(u => u.Payments).Returns(_payments.Object);
        _uow.SetupGet(u => u.Loans).Returns(_loans.Object);
    }

    private static (RazorpayEventEnvelope env, JsonElement p) Build(
        string evt, string refundId, string paymentId = "pay_1", long amountPaise = 5000_00,
        string? arn = null, string? failure = null)
    {
        var entity = new Dictionary<string, object?>
        {
            ["id"] = refundId,
            ["payment_id"] = paymentId,
            ["amount"] = amountPaise,
            ["created_at"] = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
        };
        if (arn is not null) entity["acquirer_data"] = new Dictionary<string, object?> { ["arn"] = arn };
        if (failure is not null) entity["error"] = new Dictionary<string, object?> { ["description"] = failure };
        var raw = JsonSerializer.Serialize(new
        {
            id = "evt", entity = "event", @event = evt,
            contains = new[] { "refund" },
            payload = new { refund = new { entity } },
        });
        var doc = JsonDocument.Parse(raw);
        var env = global::VelocityCredit.Infrastructure.Services.Razorpay.WebhookDispatcher
            .ParseEnvelope(doc.RootElement, raw, "sig");
        return (env, env.TryGetEntity("refund"));
    }

    private static WebhookEvent NewRecord(string evt) =>
        WebhookEvent.Receive("evt", evt, "acc", "{}", "sig", DateTime.UtcNow);

    private static Payment CapturedPayment(decimal amount = 5000m, Guid? emiId = null,
        PaymentType type = PaymentType.EmiPayment) =>
        new()
        {
            Id = Guid.NewGuid(),
            LoanId = Guid.NewGuid(),
            BorrowerId = Guid.NewGuid(),
            EmiId = emiId,
            PaymentType = type,
            RazorpayPaymentId = "pay_1",
            Status = PaymentStatus.Captured,
            Amount = amount,
            Currency = "INR",
            Receipt = "r-1",
            PaymentNumber = "p-1",
        };

    // ── refund.created ────────────────────────────────────────────────────────

    [Fact]
    public async Task RefundCreated_promotes_initiated_to_pending()
    {
        var refund = Refund.Initiate(Guid.NewGuid(), 1000m, "INR", "test", Guid.Empty, DateTime.UtcNow);
        var (env, p) = Build("refund.created", "rfnd_1");
        _refunds.Setup(r => r.GetByRazorpayRefundIdAsync("rfnd_1", default)).ReturnsAsync(refund);

        var h = new RefundCreatedHandler(_uow.Object, NullLogger<RefundCreatedHandler>.Instance);
        var r = await h.HandleAsync(NewRecord("refund.created"), env, p, default);

        r.Outcome.Should().Be(HandlerOutcome.Processed);
        refund.Status.Should().Be(RefundStatus.Pending);
        refund.RazorpayRefundId.Should().Be("rfnd_1");
    }

    [Fact]
    public async Task RefundCreated_idempotent_when_already_pending()
    {
        var refund = Refund.Initiate(Guid.NewGuid(), 1000m, "INR", "test", Guid.Empty, DateTime.UtcNow);
        refund.MarkPending("rfnd_1");
        var (env, p) = Build("refund.created", "rfnd_1");
        _refunds.Setup(r => r.GetByRazorpayRefundIdAsync("rfnd_1", default)).ReturnsAsync(refund);

        var h = new RefundCreatedHandler(_uow.Object, NullLogger<RefundCreatedHandler>.Instance);
        var r = await h.HandleAsync(NewRecord("refund.created"), env, p, default);
        r.Outcome.Should().Be(HandlerOutcome.Skipped);
    }

    [Fact]
    public async Task RefundCreated_materialises_auto_refund_for_unknown_refund()
    {
        var payment = CapturedPayment();
        var (env, p) = Build("refund.created", "rfnd_auto", paymentId: "pay_1", amountPaise: 5000_00);
        _refunds.Setup(r => r.GetByRazorpayRefundIdAsync("rfnd_auto", default)).ReturnsAsync((Refund?)null);
        _payments.Setup(r => r.GetByRazorpayPaymentIdAsync("pay_1", default)).ReturnsAsync(payment);

        Refund? added = null;
        _refunds.Setup(r => r.AddAsync(It.IsAny<Refund>(), default))
            .Callback<Refund, CancellationToken>((rf, _) => added = rf)
            .ReturnsAsync((Refund rf, CancellationToken _) => rf);

        var h = new RefundCreatedHandler(_uow.Object, NullLogger<RefundCreatedHandler>.Instance);
        var r = await h.HandleAsync(NewRecord("refund.created"), env, p, default);

        r.Outcome.Should().Be(HandlerOutcome.Processed);
        added.Should().NotBeNull();
        added!.Status.Should().Be(RefundStatus.Pending);
        added.Amount.Should().Be(5000m);
        added.RazorpayRefundId.Should().Be("rfnd_auto");
    }

    [Fact]
    public async Task RefundCreated_skips_when_payment_unknown()
    {
        var (env, p) = Build("refund.created", "rfnd_x", paymentId: "pay_404");
        _refunds.Setup(r => r.GetByRazorpayRefundIdAsync("rfnd_x", default)).ReturnsAsync((Refund?)null);
        _payments.Setup(r => r.GetByRazorpayPaymentIdAsync("pay_404", default)).ReturnsAsync((Payment?)null);

        var h = new RefundCreatedHandler(_uow.Object, NullLogger<RefundCreatedHandler>.Instance);
        var r = await h.HandleAsync(NewRecord("refund.created"), env, p, default);
        r.Outcome.Should().Be(HandlerOutcome.Skipped);
    }

    // ── refund.processed ──────────────────────────────────────────────────────

    [Fact]
    public async Task RefundProcessed_finalises_refund_and_marks_payment_partial()
    {
        var payment = CapturedPayment(5000m);
        var refund = payment.CreateRefund(2000m, "test", Guid.Empty, DateTime.UtcNow);
        refund.MarkPending("rfnd_1");

        var (env, p) = Build("refund.processed", "rfnd_1", arn: "ARN-X");
        _refunds.Setup(r => r.GetByRazorpayRefundIdAsync("rfnd_1", default)).ReturnsAsync(refund);
        _payments.Setup(r => r.GetByIdAsync(payment.Id, default)).ReturnsAsync(payment);

        var h = new RefundProcessedHandler(_uow.Object, new VelocityCredit.Application.Payments.Services.RefundFinalizer(_uow.Object, NullLogger<VelocityCredit.Application.Payments.Services.RefundFinalizer>.Instance), NullLogger<RefundProcessedHandler>.Instance);
        var r = await h.HandleAsync(NewRecord("refund.processed"), env, p, default);

        r.Outcome.Should().Be(HandlerOutcome.Processed);
        refund.Status.Should().Be(RefundStatus.Processed);
        refund.ArnNumber.Should().Be("ARN-X");
        payment.Status.Should().Be(PaymentStatus.PartiallyRefunded);
    }

    [Fact]
    public async Task RefundProcessed_full_refund_marks_payment_refunded()
    {
        var payment = CapturedPayment(5000m);
        var refund = payment.CreateRefund(5000m, "test", Guid.Empty, DateTime.UtcNow);
        refund.MarkPending("rfnd_1");
        var (env, p) = Build("refund.processed", "rfnd_1", amountPaise: 5000_00);
        _refunds.Setup(r => r.GetByRazorpayRefundIdAsync("rfnd_1", default)).ReturnsAsync(refund);
        _payments.Setup(r => r.GetByIdAsync(payment.Id, default)).ReturnsAsync(payment);

        var h = new RefundProcessedHandler(_uow.Object, new VelocityCredit.Application.Payments.Services.RefundFinalizer(_uow.Object, NullLogger<VelocityCredit.Application.Payments.Services.RefundFinalizer>.Instance), NullLogger<RefundProcessedHandler>.Instance);
        var r = await h.HandleAsync(NewRecord("refund.processed"), env, p, default);

        r.Outcome.Should().Be(HandlerOutcome.Processed);
        payment.Status.Should().Be(PaymentStatus.Refunded);
    }

    [Fact]
    public async Task RefundProcessed_emi_payment_full_refund_reverses_emi_and_loan_outstanding()
    {
        var emiId = Guid.NewGuid();
        var loanId = Guid.NewGuid();
        var payment = CapturedPayment(5000m, emiId: emiId, type: PaymentType.AutoDebit);
        payment.LoanId = loanId;
        var refund = payment.CreateRefund(5000m, "x", Guid.Empty, DateTime.UtcNow);
        refund.MarkPending("rfnd_1");
        var (env, p) = Build("refund.processed", "rfnd_1", amountPaise: 5000_00);
        _refunds.Setup(r => r.GetByRazorpayRefundIdAsync("rfnd_1", default)).ReturnsAsync(refund);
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

        var h = new RefundProcessedHandler(_uow.Object, new VelocityCredit.Application.Payments.Services.RefundFinalizer(_uow.Object, NullLogger<VelocityCredit.Application.Payments.Services.RefundFinalizer>.Instance), NullLogger<RefundProcessedHandler>.Instance);
        var r = await h.HandleAsync(NewRecord("refund.processed"), env, p, default);

        r.Outcome.Should().Be(HandlerOutcome.Processed);
        emi.Status.Should().Be(EmiStatus.Due);
        emi.PaidAmount.Should().Be(0m);
        loan.OutstandingPrincipal.Should().Be(100000m);
        loan.OutstandingAmount.Should().Be(100000m);
        loan.PaidEmiCount.Should().Be(0);
    }

    [Fact]
    public async Task RefundProcessed_idempotent_when_already_processed()
    {
        var payment = CapturedPayment();
        var refund = payment.CreateRefund(1000m, "x", Guid.Empty, DateTime.UtcNow);
        refund.MarkPending("rfnd_1");
        refund.MarkProcessed("rfnd_1", DateTime.UtcNow);
        var (env, p) = Build("refund.processed", "rfnd_1");
        _refunds.Setup(r => r.GetByRazorpayRefundIdAsync("rfnd_1", default)).ReturnsAsync(refund);
        var h = new RefundProcessedHandler(_uow.Object, new VelocityCredit.Application.Payments.Services.RefundFinalizer(_uow.Object, NullLogger<VelocityCredit.Application.Payments.Services.RefundFinalizer>.Instance), NullLogger<RefundProcessedHandler>.Instance);
        var r = await h.HandleAsync(NewRecord("refund.processed"), env, p, default);
        r.Outcome.Should().Be(HandlerOutcome.Skipped);
    }

    [Fact]
    public async Task RefundProcessed_skips_unknown_refund()
    {
        var (env, p) = Build("refund.processed", "rfnd_404");
        _refunds.Setup(r => r.GetByRazorpayRefundIdAsync("rfnd_404", default)).ReturnsAsync((Refund?)null);
        var h = new RefundProcessedHandler(_uow.Object, new VelocityCredit.Application.Payments.Services.RefundFinalizer(_uow.Object, NullLogger<VelocityCredit.Application.Payments.Services.RefundFinalizer>.Instance), NullLogger<RefundProcessedHandler>.Instance);
        var r = await h.HandleAsync(NewRecord("refund.processed"), env, p, default);
        r.Outcome.Should().Be(HandlerOutcome.Skipped);
    }

    // ── refund.failed ─────────────────────────────────────────────────────────

    [Fact]
    public async Task RefundFailed_marks_failed()
    {
        var payment = CapturedPayment();
        var refund = payment.CreateRefund(1000m, "x", Guid.Empty, DateTime.UtcNow);
        refund.MarkPending("rfnd_1");
        var (env, p) = Build("refund.failed", "rfnd_1", failure: "bank declined");
        _refunds.Setup(r => r.GetByRazorpayRefundIdAsync("rfnd_1", default)).ReturnsAsync(refund);

        var h = new RefundFailedHandler(_uow.Object, NullLogger<RefundFailedHandler>.Instance);
        var r = await h.HandleAsync(NewRecord("refund.failed"), env, p, default);
        r.Outcome.Should().Be(HandlerOutcome.Processed);
        refund.Status.Should().Be(RefundStatus.Failed);
        refund.FailureReason.Should().Contain("bank declined");
    }

    [Fact]
    public async Task RefundFailed_idempotent()
    {
        var payment = CapturedPayment();
        var refund = payment.CreateRefund(1000m, "x", Guid.Empty, DateTime.UtcNow);
        refund.MarkFailed("prior failure");
        var (env, p) = Build("refund.failed", "rfnd_1");
        // Need to also set RazorpayRefundId for lookup; use Initiated → MarkFailed doesn't set it.
        // Refund without razorpay id can't be looked up; so simulate post-Pending.
        var refund2 = Refund.Initiate(payment.Id, 1000m, "INR", "x", Guid.Empty, DateTime.UtcNow);
        refund2.MarkPending("rfnd_1");
        refund2.MarkFailed("prior failure");
        _refunds.Setup(r => r.GetByRazorpayRefundIdAsync("rfnd_1", default)).ReturnsAsync(refund2);

        var h = new RefundFailedHandler(_uow.Object, NullLogger<RefundFailedHandler>.Instance);
        var r = await h.HandleAsync(NewRecord("refund.failed"), env, p, default);
        r.Outcome.Should().Be(HandlerOutcome.Skipped);
    }

    [Fact]
    public async Task RefundFailed_skips_when_already_processed()
    {
        var payment = CapturedPayment();
        var refund = Refund.Initiate(payment.Id, 1000m, "INR", "x", Guid.Empty, DateTime.UtcNow);
        refund.MarkPending("rfnd_1");
        refund.MarkProcessed("rfnd_1", DateTime.UtcNow);
        var (env, p) = Build("refund.failed", "rfnd_1");
        _refunds.Setup(r => r.GetByRazorpayRefundIdAsync("rfnd_1", default)).ReturnsAsync(refund);

        var h = new RefundFailedHandler(_uow.Object, NullLogger<RefundFailedHandler>.Instance);
        var r = await h.HandleAsync(NewRecord("refund.failed"), env, p, default);
        r.Outcome.Should().Be(HandlerOutcome.Skipped);
    }
}

/// <summary>Tests for the 4 dispute handlers (Phase 02 §14).</summary>
public class DisputeHandlersTests
{
    private readonly Mock<IUnitOfWork> _uow = new();
    private readonly Mock<IDisputeRepository> _disputes = new();
    private readonly Mock<IPaymentRepository> _payments = new();

    public DisputeHandlersTests()
    {
        _uow.SetupGet(u => u.Disputes).Returns(_disputes.Object);
        _uow.SetupGet(u => u.Payments).Returns(_payments.Object);
    }

    private static (RazorpayEventEnvelope env, JsonElement p) Build(
        string evt, string disputeId, string? paymentId = "pay_1", long amountPaise = 5000_00,
        string? reason = "fraud")
    {
        var entity = new Dictionary<string, object?>
        {
            ["id"] = disputeId,
            ["payment_id"] = paymentId,
            ["amount"] = amountPaise,
            ["currency"] = "INR",
            ["reason_code"] = reason,
            ["created_at"] = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
        };
        var raw = JsonSerializer.Serialize(new
        {
            id = "evt", entity = "event", @event = evt,
            contains = new[] { "dispute" },
            payload = new { dispute = new { entity } },
        });
        var doc = JsonDocument.Parse(raw);
        var env = global::VelocityCredit.Infrastructure.Services.Razorpay.WebhookDispatcher
            .ParseEnvelope(doc.RootElement, raw, "sig");
        return (env, env.TryGetEntity("dispute"));
    }

    private static WebhookEvent NewRecord(string evt) =>
        WebhookEvent.Receive("evt", evt, "acc", "{}", "sig", DateTime.UtcNow);

    [Fact]
    public async Task Created_opens_new_dispute_for_known_payment()
    {
        var payment = new Payment
        {
            Id = Guid.NewGuid(), Amount = 5000m, Currency = "INR",
            RazorpayPaymentId = "pay_1", Status = PaymentStatus.Captured,
            Receipt = "r", PaymentNumber = "p", LoanId = Guid.NewGuid(), BorrowerId = Guid.NewGuid(),
        };
        _disputes.Setup(r => r.GetByRazorpayDisputeIdAsync("disp_1", default)).ReturnsAsync((Dispute?)null);
        _payments.Setup(r => r.GetByRazorpayPaymentIdAsync("pay_1", default)).ReturnsAsync(payment);

        Dispute? added = null;
        _disputes.Setup(r => r.AddAsync(It.IsAny<Dispute>(), default))
            .Callback<Dispute, CancellationToken>((d, _) => added = d)
            .ReturnsAsync((Dispute d, CancellationToken _) => d);

        var (env, p) = Build("payment.dispute.created", "disp_1");
        var h = new DisputeCreatedHandler(_uow.Object, NullLogger<DisputeCreatedHandler>.Instance);
        var r = await h.HandleAsync(NewRecord("payment.dispute.created"), env, p, default);

        r.Outcome.Should().Be(HandlerOutcome.Processed);
        added.Should().NotBeNull();
        added!.PaymentId.Should().Be(payment.Id);
        added.RazorpayDisputeId.Should().Be("disp_1");
        added.Status.Should().Be(DisputeStatus.Open);
        added.Amount.Should().Be(5000m);
    }

    [Fact]
    public async Task Created_idempotent_when_dispute_exists()
    {
        var existing = Dispute.Open(Guid.NewGuid(), "disp_1", 100m, "INR", "fraud", DateTime.UtcNow);
        _disputes.Setup(r => r.GetByRazorpayDisputeIdAsync("disp_1", default)).ReturnsAsync(existing);
        var (env, p) = Build("payment.dispute.created", "disp_1");
        var h = new DisputeCreatedHandler(_uow.Object, NullLogger<DisputeCreatedHandler>.Instance);
        var r = await h.HandleAsync(NewRecord("payment.dispute.created"), env, p, default);
        r.Outcome.Should().Be(HandlerOutcome.Skipped);
    }

    [Fact]
    public async Task Created_skips_unknown_payment()
    {
        _disputes.Setup(r => r.GetByRazorpayDisputeIdAsync(It.IsAny<string>(), default)).ReturnsAsync((Dispute?)null);
        _payments.Setup(r => r.GetByRazorpayPaymentIdAsync(It.IsAny<string>(), default)).ReturnsAsync((Payment?)null);
        var (env, p) = Build("payment.dispute.created", "disp_1", paymentId: "pay_404");
        var h = new DisputeCreatedHandler(_uow.Object, NullLogger<DisputeCreatedHandler>.Instance);
        var r = await h.HandleAsync(NewRecord("payment.dispute.created"), env, p, default);
        r.Outcome.Should().Be(HandlerOutcome.Skipped);
    }

    [Fact]
    public async Task Won_transitions_open_to_won()
    {
        var d = Dispute.Open(Guid.NewGuid(), "disp_1", 100m, "INR", "fraud", DateTime.UtcNow);
        _disputes.Setup(r => r.GetByRazorpayDisputeIdAsync("disp_1", default)).ReturnsAsync(d);
        var (env, p) = Build("payment.dispute.won", "disp_1");
        var h = new DisputeWonHandler(_uow.Object, NullLogger<DisputeWonHandler>.Instance);
        var r = await h.HandleAsync(NewRecord("payment.dispute.won"), env, p, default);
        r.Outcome.Should().Be(HandlerOutcome.Processed);
        d.Status.Should().Be(DisputeStatus.Won);
    }

    [Fact]
    public async Task Won_idempotent_when_already_won()
    {
        var d = Dispute.Open(Guid.NewGuid(), "disp_1", 100m, "INR", "fraud", DateTime.UtcNow);
        d.MarkWon(null, DateTime.UtcNow);
        _disputes.Setup(r => r.GetByRazorpayDisputeIdAsync("disp_1", default)).ReturnsAsync(d);
        var (env, p) = Build("payment.dispute.won", "disp_1");
        var h = new DisputeWonHandler(_uow.Object, NullLogger<DisputeWonHandler>.Instance);
        var r = await h.HandleAsync(NewRecord("payment.dispute.won"), env, p, default);
        r.Outcome.Should().Be(HandlerOutcome.Skipped);
    }

    [Fact]
    public async Task Won_skips_when_dispute_already_lost()
    {
        var d = Dispute.Open(Guid.NewGuid(), "disp_1", 100m, "INR", "fraud", DateTime.UtcNow);
        d.MarkLost(null, DateTime.UtcNow);
        _disputes.Setup(r => r.GetByRazorpayDisputeIdAsync("disp_1", default)).ReturnsAsync(d);
        var (env, p) = Build("payment.dispute.won", "disp_1");
        var h = new DisputeWonHandler(_uow.Object, NullLogger<DisputeWonHandler>.Instance);
        var r = await h.HandleAsync(NewRecord("payment.dispute.won"), env, p, default);
        r.Outcome.Should().Be(HandlerOutcome.Skipped);
    }

    [Fact]
    public async Task Lost_transitions_to_lost()
    {
        var d = Dispute.Open(Guid.NewGuid(), "disp_1", 100m, "INR", "fraud", DateTime.UtcNow);
        _disputes.Setup(r => r.GetByRazorpayDisputeIdAsync("disp_1", default)).ReturnsAsync(d);
        var (env, p) = Build("payment.dispute.lost", "disp_1");
        var h = new DisputeLostHandler(_uow.Object, NullLogger<DisputeLostHandler>.Instance);
        var r = await h.HandleAsync(NewRecord("payment.dispute.lost"), env, p, default);
        r.Outcome.Should().Be(HandlerOutcome.Processed);
        d.Status.Should().Be(DisputeStatus.Lost);
    }

    [Fact]
    public async Task Closed_transitions_to_closed()
    {
        var d = Dispute.Open(Guid.NewGuid(), "disp_1", 100m, "INR", "fraud", DateTime.UtcNow);
        _disputes.Setup(r => r.GetByRazorpayDisputeIdAsync("disp_1", default)).ReturnsAsync(d);
        var (env, p) = Build("payment.dispute.closed", "disp_1");
        var h = new DisputeClosedHandler(_uow.Object, NullLogger<DisputeClosedHandler>.Instance);
        var r = await h.HandleAsync(NewRecord("payment.dispute.closed"), env, p, default);
        r.Outcome.Should().Be(HandlerOutcome.Processed);
        d.Status.Should().Be(DisputeStatus.Closed);
    }

    [Fact]
    public async Task Closed_skips_when_already_resolved()
    {
        var d = Dispute.Open(Guid.NewGuid(), "disp_1", 100m, "INR", "fraud", DateTime.UtcNow);
        d.MarkWon(null, DateTime.UtcNow);
        _disputes.Setup(r => r.GetByRazorpayDisputeIdAsync("disp_1", default)).ReturnsAsync(d);
        var (env, p) = Build("payment.dispute.closed", "disp_1");
        var h = new DisputeClosedHandler(_uow.Object, NullLogger<DisputeClosedHandler>.Instance);
        var r = await h.HandleAsync(NewRecord("payment.dispute.closed"), env, p, default);
        r.Outcome.Should().Be(HandlerOutcome.Skipped);
    }
}
