using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;
using FluentAssertions;
using Xunit;

namespace VelocityCredit.UnitTests.Domain.Entities.Payments;

[Trait("Category", "Unit")]
[Trait("Feature", "Payments")]
[Trait("Entity", "Refund")]
public class RefundTests
{
    // ── Initiate ──────────────────────────────────────────────────────────────

    [Fact]
    public void Initiate_WithValidArgs_ReturnsRefundInInitiatedStatus()
    {
        var paymentId = Guid.NewGuid();
        var initiatedBy = Guid.NewGuid();
        var initiatedAt = DateTime.UtcNow;

        var refund = Refund.Initiate(paymentId, 1500m, "INR", "duplicate charge", initiatedBy, initiatedAt);

        refund.Status.Should().Be(RefundStatus.Initiated);
        refund.PaymentId.Should().Be(paymentId);
        refund.Amount.Should().Be(1500m);
        refund.Currency.Should().Be("INR");
        refund.Reason.Should().Be("duplicate charge");
        refund.InitiatedBy.Should().Be(initiatedBy);
        refund.InitiatedAt.Should().Be(initiatedAt);
        refund.RazorpayRefundId.Should().BeNull();
    }

    [Fact]
    public void Initiate_RoundsAmountToTwoDecimals()
    {
        var refund = Refund.Initiate(
            Guid.NewGuid(), 1500.555m, "INR", "x", Guid.NewGuid(), DateTime.UtcNow);

        refund.Amount.Should().Be(1500.56m);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Initiate_WithNonPositiveAmount_Throws(decimal amount)
    {
        var act = () => Refund.Initiate(
            Guid.NewGuid(), amount, "INR", "x", Guid.NewGuid(), DateTime.UtcNow);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Initiate_WithEmptyPaymentId_Throws()
    {
        var act = () => Refund.Initiate(
            Guid.Empty, 1m, "INR", "x", Guid.NewGuid(), DateTime.UtcNow);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Initiate_WithEmptyInitiatedBy_AllowsSystemRefund()
    {
        // Phase 02 §13.1 — Razorpay-initiated auto-refunds (e.g. failed-payment
        // late refund) have no admin initiator. We allow Guid.Empty as a sentinel
        // for "system" rather than throwing.
        var refund = Refund.Initiate(
            Guid.NewGuid(), 1m, "INR", "x", Guid.Empty, DateTime.UtcNow);
        refund.Status.Should().Be(RefundStatus.Initiated);
        refund.InitiatedBy.Should().Be(Guid.Empty);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Initiate_WithBlankReason_Throws(string? reason)
    {
        var act = () => Refund.Initiate(
            Guid.NewGuid(), 1m, "INR", reason!, Guid.NewGuid(), DateTime.UtcNow);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Initiate_WithReasonOver512Chars_Throws()
    {
        var longReason = new string('x', 513);
        var act = () => Refund.Initiate(
            Guid.NewGuid(), 1m, "INR", longReason, Guid.NewGuid(), DateTime.UtcNow);
        act.Should().Throw<ArgumentException>().WithMessage("*512*");
    }

    [Fact]
    public void Initiate_WithReasonExactly512Chars_Allowed()
    {
        var reason = new string('x', 512);
        var refund = Refund.Initiate(
            Guid.NewGuid(), 1m, "INR", reason, Guid.NewGuid(), DateTime.UtcNow);
        refund.Reason.Length.Should().Be(512);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Initiate_WithBlankCurrency_Throws(string? currency)
    {
        var act = () => Refund.Initiate(
            Guid.NewGuid(), 1m, currency!, "x", Guid.NewGuid(), DateTime.UtcNow);
        act.Should().Throw<ArgumentException>();
    }

    // ── MarkPending ───────────────────────────────────────────────────────────

    [Fact]
    public void MarkPending_FromInitiated_TransitionsToPendingAndStoresId()
    {
        var refund = Initiated();
        refund.MarkPending("rfnd_abc");

        refund.Status.Should().Be(RefundStatus.Pending);
        refund.RazorpayRefundId.Should().Be("rfnd_abc");
    }

    [Theory]
    [InlineData(RefundStatus.Pending)]
    [InlineData(RefundStatus.Processed)]
    [InlineData(RefundStatus.Failed)]
    public void MarkPending_FromAnyOtherStatus_Throws(RefundStatus status)
    {
        var refund = Initiated();
        ForceStatus(refund, status);
        var act = () => refund.MarkPending("rfnd_abc");
        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void MarkPending_WithDifferentRazorpayId_Throws()
    {
        var refund = Initiated();
        refund.RazorpayRefundId = "rfnd_old";
        var act = () => refund.MarkPending("rfnd_new");
        act.Should().Throw<InvalidOperationException>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void MarkPending_WithBlankId_Throws(string? id)
    {
        var refund = Initiated();
        var act = () => refund.MarkPending(id!);
        act.Should().Throw<ArgumentException>();
    }

    // ── MarkProcessed ─────────────────────────────────────────────────────────

    [Fact]
    public void MarkProcessed_FromPending_TransitionsAndStampsTimestampAndArn()
    {
        var refund = Initiated();
        refund.MarkPending("rfnd_abc");
        var processedAt = DateTime.UtcNow;

        refund.MarkProcessed("rfnd_abc", processedAt, "ARN12345");

        refund.Status.Should().Be(RefundStatus.Processed);
        refund.ProcessedAt.Should().Be(processedAt);
        refund.ArnNumber.Should().Be("ARN12345");
    }

    [Fact]
    public void MarkProcessed_DirectlyFromInitiated_AllowedForSyncPaths()
    {
        var refund = Initiated();
        refund.MarkProcessed("rfnd_abc", DateTime.UtcNow);
        refund.Status.Should().Be(RefundStatus.Processed);
        refund.RazorpayRefundId.Should().Be("rfnd_abc");
    }

    [Fact]
    public void MarkProcessed_Idempotent_WithSameId_NoOp()
    {
        var refund = Initiated();
        refund.MarkProcessed("rfnd_abc", DateTime.UtcNow);

        var act = () => refund.MarkProcessed("rfnd_abc", DateTime.UtcNow.AddMinutes(1));
        act.Should().NotThrow();
        refund.Status.Should().Be(RefundStatus.Processed);
    }

    [Fact]
    public void MarkProcessed_WithDifferentId_AfterAlreadyProcessed_Throws()
    {
        var refund = Initiated();
        refund.MarkProcessed("rfnd_abc", DateTime.UtcNow);

        var act = () => refund.MarkProcessed("rfnd_xyz", DateTime.UtcNow);
        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void MarkProcessed_FromFailed_Throws()
    {
        var refund = Initiated();
        refund.MarkFailed("not enough balance");

        var act = () => refund.MarkProcessed("rfnd_abc", DateTime.UtcNow);
        act.Should().Throw<InvalidOperationException>();
    }

    // ── MarkFailed ────────────────────────────────────────────────────────────

    [Fact]
    public void MarkFailed_FromInitiated_TransitionsToFailed()
    {
        var refund = Initiated();
        refund.MarkFailed("rejected");
        refund.Status.Should().Be(RefundStatus.Failed);
        refund.FailureReason.Should().Be("rejected");
    }

    [Fact]
    public void MarkFailed_FromPending_TransitionsToFailed()
    {
        var refund = Initiated();
        refund.MarkPending("rfnd_x");
        refund.MarkFailed("network");
        refund.Status.Should().Be(RefundStatus.Failed);
    }

    [Fact]
    public void MarkFailed_AfterProcessed_Throws()
    {
        var refund = Initiated();
        refund.MarkProcessed("rfnd_x", DateTime.UtcNow);
        var act = () => refund.MarkFailed("late");
        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void MarkFailed_Idempotent()
    {
        var refund = Initiated();
        refund.MarkFailed("first");
        var firstReason = refund.FailureReason;
        refund.MarkFailed("second");
        refund.FailureReason.Should().Be(firstReason);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void MarkFailed_WithBlankReason_Throws(string? reason)
    {
        var refund = Initiated();
        var act = () => refund.MarkFailed(reason!);
        act.Should().Throw<ArgumentException>();
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static Refund Initiated() =>
        Refund.Initiate(Guid.NewGuid(), 1000m, "INR", "test", Guid.NewGuid(), DateTime.UtcNow);

    private static void ForceStatus(Refund r, RefundStatus s) => r.Status = s;
}
