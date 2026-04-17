using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;
using FluentAssertions;
using Xunit;

namespace VelocityCredit.UnitTests.Domain.Entities.Payments;

[Trait("Category", "Unit")]
[Trait("Feature", "Payments")]
[Trait("Entity", "Payment")]
public class PaymentTests
{
    // ── MarkAsProcessing ──────────────────────────────────────────────────────

    [Fact]
    public void MarkAsProcessing_WhenInitiated_TransitionsToProcessing()
    {
        var payment = CreatePayment(PaymentStatus.Initiated);
        payment.MarkAsProcessing("order_abc123");

        payment.Status.Should().Be(PaymentStatus.Processing);
        payment.RazorpayOrderId.Should().Be("order_abc123");
    }

    [Theory]
    [InlineData(PaymentStatus.Processing)]
    [InlineData(PaymentStatus.Captured)]
    [InlineData(PaymentStatus.Failed)]
    [InlineData(PaymentStatus.Refunded)]
    public void MarkAsProcessing_WhenNotInitiated_ThrowsInvalidOperation(PaymentStatus status)
    {
        var payment = CreatePayment(status);
        var act = () => payment.MarkAsProcessing("order_abc123");
        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void MarkAsProcessing_WithNullOrderId_ThrowsArgumentException()
    {
        var payment = CreatePayment(PaymentStatus.Initiated);
        var act = () => payment.MarkAsProcessing(null!);
        act.Should().Throw<ArgumentException>();
    }

    // ── MarkAsCaptured ────────────────────────────────────────────────────────

    [Fact]
    public void MarkAsCaptured_WhenProcessing_TransitionsToCaptured()
    {
        var payment = CreatePayment(PaymentStatus.Processing);
        var capturedAt = DateTime.UtcNow;

        payment.MarkAsCaptured("pay_xyz", "sig_abc", "upi", "vpa@bank", capturedAt);

        payment.Status.Should().Be(PaymentStatus.Captured);
        payment.RazorpayPaymentId.Should().Be("pay_xyz");
        payment.RazorpaySignature.Should().Be("sig_abc");
        payment.PaymentMethod.Should().Be("upi");
        payment.PaymentMethodDetail.Should().Be("vpa@bank");
        payment.CapturedAt.Should().Be(capturedAt);
    }

    [Fact]
    public void MarkAsCaptured_WhenAlreadyCapturedWithSamePaymentId_IsIdempotent()
    {
        var payment = CreatePayment(PaymentStatus.Captured);
        payment.RazorpayPaymentId = "pay_xyz";

        // Should not throw — idempotent no-op
        var act = () => payment.MarkAsCaptured("pay_xyz", "sig_abc", "upi", null, DateTime.UtcNow);
        act.Should().NotThrow();
        payment.Status.Should().Be(PaymentStatus.Captured);
    }

    [Fact]
    public void MarkAsCaptured_WhenAlreadyHasDifferentPaymentId_ThrowsDataCorruption()
    {
        var payment = CreatePayment(PaymentStatus.Processing);
        payment.RazorpayPaymentId = "pay_existing";

        var act = () => payment.MarkAsCaptured("pay_different", "sig", null, null, DateTime.UtcNow);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*already*");
    }

    [Theory]
    [InlineData(PaymentStatus.Initiated)]
    [InlineData(PaymentStatus.Failed)]
    [InlineData(PaymentStatus.Refunded)]
    public void MarkAsCaptured_WhenNotProcessing_ThrowsInvalidOperation(PaymentStatus status)
    {
        var payment = CreatePayment(status);
        var act = () => payment.MarkAsCaptured("pay_xyz", "sig", null, null, DateTime.UtcNow);
        act.Should().Throw<InvalidOperationException>();
    }

    // ── MarkAsFailed ──────────────────────────────────────────────────────────

    [Theory]
    [InlineData(PaymentStatus.Initiated)]
    [InlineData(PaymentStatus.Processing)]
    public void MarkAsFailed_WhenInitiatedOrProcessing_TransitionsToFailed(PaymentStatus status)
    {
        var payment = CreatePayment(status);
        payment.MarkAsFailed("Order expired");

        payment.Status.Should().Be(PaymentStatus.Failed);
        payment.FailureReason.Should().Be("Order expired");
    }

    [Fact]
    public void MarkAsFailed_WhenAlreadyFailed_IsIdempotent()
    {
        var payment = CreatePayment(PaymentStatus.Failed);
        var act = () => payment.MarkAsFailed("Another reason");
        act.Should().NotThrow();
    }

    [Theory]
    [InlineData(PaymentStatus.Captured)]
    [InlineData(PaymentStatus.Refunded)]
    public void MarkAsFailed_WhenCapturedOrRefunded_ThrowsInvalidOperation(PaymentStatus status)
    {
        var payment = CreatePayment(status);
        var act = () => payment.MarkAsFailed("reason");
        act.Should().Throw<InvalidOperationException>();
    }

    // ── PrepareRetry ──────────────────────────────────────────────────────────

    [Fact]
    public void PrepareRetry_WhenFailed_ResetsToInitiatedAndClearsGatewayFields()
    {
        var payment = CreatePayment(PaymentStatus.Failed);
        payment.RazorpayOrderId = "order_old";
        payment.RazorpayPaymentId = "pay_old";
        payment.RazorpaySignature = "sig_old";
        payment.PaymentMethod = "upi";
        payment.PaymentMethodDetail = "user@okbank";
        payment.FailureReason = "insufficient_funds";

        payment.PrepareRetry();

        payment.Status.Should().Be(PaymentStatus.Initiated);
        payment.RazorpayOrderId.Should().BeNull();
        payment.RazorpayPaymentId.Should().BeNull();
        payment.RazorpaySignature.Should().BeNull();
        payment.PaymentMethod.Should().BeNull();
        payment.PaymentMethodDetail.Should().BeNull();
        payment.FailureReason.Should().BeNull();
    }

    [Fact]
    public void PrepareRetry_ThenMarkAsProcessing_AttachesNewOrderId()
    {
        var payment = CreatePayment(PaymentStatus.Failed);
        payment.RazorpayOrderId = "order_old";

        payment.PrepareRetry();
        payment.MarkAsProcessing("order_new");

        payment.Status.Should().Be(PaymentStatus.Processing);
        payment.RazorpayOrderId.Should().Be("order_new");
    }

    [Fact]
    public void PrepareRetry_PreservesOriginalInitiatedAt()
    {
        var originalInitiatedAt = DateTime.UtcNow.AddDays(-2);
        var payment = CreatePayment(PaymentStatus.Failed);
        payment.InitiatedAt = originalInitiatedAt;

        payment.PrepareRetry();

        payment.InitiatedAt.Should().Be(originalInitiatedAt);
    }

    [Theory]
    [InlineData(PaymentStatus.Initiated)]
    [InlineData(PaymentStatus.Processing)]
    [InlineData(PaymentStatus.Captured)]
    [InlineData(PaymentStatus.Refunded)]
    public void PrepareRetry_WhenNotFailed_ThrowsInvalidOperation(PaymentStatus status)
    {
        var payment = CreatePayment(status);
        var act = () => payment.PrepareRetry();
        act.Should().Throw<InvalidOperationException>();
    }

    // ── Refund ────────────────────────────────────────────────────────────────

    [Fact]
    public void Refund_WhenCaptured_TransitionsToRefunded()
    {
        var payment = CreatePayment(PaymentStatus.Captured, amount: 10000m);
        var refundedAt = DateTime.UtcNow;

        payment.Refund("rfnd_123", 10000m, refundedAt);

        payment.Status.Should().Be(PaymentStatus.Refunded);
        payment.RefundId.Should().Be("rfnd_123");
        payment.RefundAmount.Should().Be(10000m);
        payment.RefundedAt.Should().Be(refundedAt);
    }

    [Fact]
    public void Refund_WithPartialAmount_Allowed()
    {
        var payment = CreatePayment(PaymentStatus.Captured, amount: 10000m);
        payment.Refund("rfnd_123", 5000m, DateTime.UtcNow);

        payment.RefundAmount.Should().Be(5000m);
    }

    [Fact]
    public void Refund_WhenAlreadyRefunded_ThrowsInvalidOperation()
    {
        var payment = CreatePayment(PaymentStatus.Refunded, amount: 10000m);
        var act = () => payment.Refund("rfnd_456", 5000m, DateTime.UtcNow);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*already*refunded*");
    }

    [Fact]
    public void Refund_WithAmountExceedingPayment_ThrowsArgumentOutOfRange()
    {
        var payment = CreatePayment(PaymentStatus.Captured, amount: 10000m);
        var act = () => payment.Refund("rfnd_123", 15000m, DateTime.UtcNow);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Refund_WithZeroAmount_ThrowsArgumentOutOfRange()
    {
        var payment = CreatePayment(PaymentStatus.Captured, amount: 10000m);
        var act = () => payment.Refund("rfnd_123", 0m, DateTime.UtcNow);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    // ── SetReconciliation ─────────────────────────────────────────────────────

    [Theory]
    [InlineData(PaymentStatus.Captured)]
    [InlineData(PaymentStatus.Refunded)]
    public void SetReconciliation_WhenCapturedOrRefunded_UpdatesStatus(PaymentStatus status)
    {
        var payment = CreatePayment(status);
        var reportId = Guid.NewGuid();
        var reconciledBy = Guid.NewGuid();
        payment.SetReconciliation(ReconciliationStatus.Matched, reportId, reconciledBy, "Auto-matched");

        payment.ReconciliationStatus.Should().Be(ReconciliationStatus.Matched);
        payment.ReconciliationNotes.Should().Be("Auto-matched");
        payment.ReconciliationReportId.Should().Be(reportId);
        payment.ReconciledBy.Should().Be(reconciledBy);
        payment.ReconciledAt.Should().NotBeNull();
    }

    [Theory]
    [InlineData(PaymentStatus.Initiated)]
    [InlineData(PaymentStatus.Processing)]
    [InlineData(PaymentStatus.Failed)]
    public void SetReconciliation_WhenNotCapturedOrRefunded_ThrowsInvalidOperation(PaymentStatus status)
    {
        var payment = CreatePayment(status);
        var act = () => payment.SetReconciliation(ReconciliationStatus.Matched, null, null, null);
        act.Should().Throw<InvalidOperationException>();
    }

    // ── SetOrchestrationAudit ─────────────────────────────────────────────────

    [Fact]
    public void SetOrchestrationAudit_StoresJson()
    {
        var payment = CreatePayment(PaymentStatus.Initiated);
        payment.SetOrchestrationAudit("{\"step\":\"Completed\"}");
        payment.OrchestrationAudit.Should().Be("{\"step\":\"Completed\"}");
    }

    // ── Constructor Defaults ──────────────────────────────────────────────────

    [Fact]
    public void NewPayment_HasDefaultValues()
    {
        var payment = new Payment();

        payment.Status.Should().Be(PaymentStatus.Initiated);
        payment.Currency.Should().Be("INR");
        payment.ReconciliationStatus.Should().Be(ReconciliationStatus.Pending);
        payment.CorrelationId.Should().NotBeEmpty();
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static Payment CreatePayment(
        PaymentStatus status = PaymentStatus.Initiated,
        decimal amount = 10_000m)
    {
        return new Payment
        {
            LoanId = Guid.NewGuid(),
            BorrowerId = Guid.NewGuid(),
            PaymentNumber = "VCP-20260412-00001",
            Amount = amount,
            PaymentType = PaymentType.EmiPayment,
            Status = status,
            Receipt = "vc-emi-test-1",
            InitiatedAt = DateTime.UtcNow,
        };
    }
}
