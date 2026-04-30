using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;
using FluentAssertions;
using Xunit;

namespace VelocityCredit.UnitTests.Domain.Entities.Payments;

/// <summary>
/// Tests for the Phase-01 Razorpay-Completion additions to <see cref="Payment"/>:
/// the <c>Refunds</c>/<c>Disputes</c> navigations, <c>TotalRefundedAmount</c>,
/// <c>CreateRefund</c>, and <c>RegisterRefund</c> (drives the new
/// <see cref="PaymentStatus.PartiallyRefunded"/> state).
/// </summary>
[Trait("Category", "Unit")]
[Trait("Feature", "Payments")]
[Trait("Entity", "Payment")]
public class PaymentRefundCollectionTests
{
    // ── TotalRefundedAmount (computed) ────────────────────────────────────────

    [Fact]
    public void TotalRefundedAmount_OnFreshPayment_IsZero()
    {
        var p = NewCaptured(10_000m);
        p.TotalRefundedAmount.Should().Be(0m);
    }

    [Fact]
    public void TotalRefundedAmount_OnlyCountsProcessedRefunds()
    {
        var p = NewCaptured(10_000m);
        var r1 = p.CreateRefund(2000m, "x", Guid.NewGuid(), DateTime.UtcNow);
        var r2 = p.CreateRefund(3000m, "y", Guid.NewGuid(), DateTime.UtcNow);
        var r3 = p.CreateRefund(1000m, "z", Guid.NewGuid(), DateTime.UtcNow);

        r1.MarkProcessed("rfnd_1", DateTime.UtcNow);
        r2.MarkPending("rfnd_2"); // pending — not counted
        r3.MarkFailed("declined");  // failed — not counted

        p.TotalRefundedAmount.Should().Be(2000m);
    }

    // ── CreateRefund ──────────────────────────────────────────────────────────

    [Fact]
    public void CreateRefund_FromCaptured_AttachesAndReturnsInitiatedRefund()
    {
        var p = NewCaptured(10_000m);
        var r = p.CreateRefund(1500m, "duplicate", Guid.NewGuid(), DateTime.UtcNow);

        r.Status.Should().Be(RefundStatus.Initiated);
        r.PaymentId.Should().Be(p.Id);
        p.Refunds.Should().Contain(r);
    }

    [Fact]
    public void CreateRefund_AfterProcessedRefund_FromPartiallyRefunded_Allowed()
    {
        var p = NewCaptured(10_000m);
        var first = p.CreateRefund(4000m, "x", Guid.NewGuid(), DateTime.UtcNow);
        first.MarkProcessed("rfnd_1", DateTime.UtcNow);
        p.RegisterRefund(first);
        p.Status.Should().Be(PaymentStatus.PartiallyRefunded);

        var second = p.CreateRefund(2000m, "y", Guid.NewGuid(), DateTime.UtcNow);
        second.Status.Should().Be(RefundStatus.Initiated);
    }

    [Fact]
    public void CreateRefund_ExceedingRemainingBalance_Throws()
    {
        var p = NewCaptured(10_000m);
        p.CreateRefund(6000m, "x", Guid.NewGuid(), DateTime.UtcNow); // initiated, claims balance

        var act = () => p.CreateRefund(5000m, "y", Guid.NewGuid(), DateTime.UtcNow);
        act.Should().Throw<ArgumentOutOfRangeException>().WithMessage("*remaining*");
    }

    [Fact]
    public void CreateRefund_CountsPendingTowardClaimedBalance()
    {
        var p = NewCaptured(10_000m);
        var r1 = p.CreateRefund(7000m, "x", Guid.NewGuid(), DateTime.UtcNow);
        r1.MarkPending("rfnd_1"); // still claims 7000

        var act = () => p.CreateRefund(4000m, "y", Guid.NewGuid(), DateTime.UtcNow);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void CreateRefund_DoesNotCountFailedRefunds()
    {
        var p = NewCaptured(10_000m);
        var r1 = p.CreateRefund(7000m, "x", Guid.NewGuid(), DateTime.UtcNow);
        r1.MarkFailed("declined"); // released

        var r2 = p.CreateRefund(7000m, "y", Guid.NewGuid(), DateTime.UtcNow);
        r2.Should().NotBeNull();
    }

    [Theory]
    [InlineData(PaymentStatus.Initiated)]
    [InlineData(PaymentStatus.Processing)]
    [InlineData(PaymentStatus.Failed)]
    [InlineData(PaymentStatus.Refunded)]
    public void CreateRefund_FromInvalidStatus_Throws(PaymentStatus status)
    {
        var p = NewCaptured(10_000m);
        p.Status = status;
        var act = () => p.CreateRefund(1m, "x", Guid.NewGuid(), DateTime.UtcNow);
        act.Should().Throw<InvalidOperationException>();
    }

    // ── RegisterRefund — state machine ────────────────────────────────────────

    [Fact]
    public void RegisterRefund_PartialAmount_TransitionsToPartiallyRefunded()
    {
        var p = NewCaptured(10_000m);
        var r = p.CreateRefund(3000m, "x", Guid.NewGuid(), DateTime.UtcNow);
        r.MarkProcessed("rfnd_1", DateTime.UtcNow);

        p.RegisterRefund(r);

        p.Status.Should().Be(PaymentStatus.PartiallyRefunded);
        p.TotalRefundedAmount.Should().Be(3000m);
        p.RefundAmount.Should().Be(3000m); // legacy column mirror
        p.RefundId.Should().Be("rfnd_1");
    }

    [Fact]
    public void RegisterRefund_SumEqualsAmount_TransitionsToRefunded()
    {
        var p = NewCaptured(10_000m);
        var r1 = p.CreateRefund(4000m, "x", Guid.NewGuid(), DateTime.UtcNow);
        var r2 = p.CreateRefund(6000m, "y", Guid.NewGuid(), DateTime.UtcNow);

        // First refund processes — partial.
        r1.MarkProcessed("rfnd_1", DateTime.UtcNow);
        p.RegisterRefund(r1);
        p.Status.Should().Be(PaymentStatus.PartiallyRefunded);

        // Second refund processes — full.
        r2.MarkProcessed("rfnd_2", DateTime.UtcNow);
        p.RegisterRefund(r2);
        p.Status.Should().Be(PaymentStatus.Refunded);
        p.TotalRefundedAmount.Should().Be(10_000m);
    }

    [Fact]
    public void RegisterRefund_OnlyInitiatedRefunds_LeavesStatusUnchanged()
    {
        var p = NewCaptured(10_000m);
        var r = p.CreateRefund(1m, "x", Guid.NewGuid(), DateTime.UtcNow);
        // r is still Initiated

        p.RegisterRefund(r);

        p.Status.Should().Be(PaymentStatus.Captured);
    }

    [Fact]
    public void RegisterRefund_Idempotent_OnSameRefund()
    {
        var p = NewCaptured(10_000m);
        var r = p.CreateRefund(3000m, "x", Guid.NewGuid(), DateTime.UtcNow);
        r.MarkProcessed("rfnd_1", DateTime.UtcNow);

        p.RegisterRefund(r);
        p.RegisterRefund(r); // second call must not double-count

        p.Status.Should().Be(PaymentStatus.PartiallyRefunded);
        p.TotalRefundedAmount.Should().Be(3000m);
    }

    [Fact]
    public void RegisterRefund_WithRefundForDifferentPayment_Throws()
    {
        var p = NewCaptured(10_000m);
        var alien = Refund.Initiate(Guid.NewGuid(), 100m, "INR", "x", Guid.NewGuid(), DateTime.UtcNow);

        var act = () => p.RegisterRefund(alien);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void RegisterRefund_WhenStatusInvalid_Throws()
    {
        var p = NewCaptured(10_000m);
        p.Status = PaymentStatus.Failed;
        var orphanRefund = Refund.Initiate(p.Id, 1m, "INR", "x", Guid.NewGuid(), DateTime.UtcNow);
        orphanRefund.MarkProcessed("rfnd_1", DateTime.UtcNow);

        var act = () => p.RegisterRefund(orphanRefund);
        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void RegisterRefund_WithNullRefund_Throws()
    {
        var p = NewCaptured(10_000m);
        var act = () => p.RegisterRefund(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Refund_LegacyMethod_AllowedFromPartiallyRefunded()
    {
        // Backwards-compat: existing handler may call Payment.Refund() directly
        // when migrating from a partially-refunded state.
        var p = NewCaptured(10_000m);
        p.Status = PaymentStatus.PartiallyRefunded;
        p.Refund("rfnd_full", 10_000m, DateTime.UtcNow);
        p.Status.Should().Be(PaymentStatus.Refunded);
    }

    [Fact]
    public void SetReconciliation_WhenPartiallyRefunded_Allowed()
    {
        var p = NewCaptured(10_000m);
        p.Status = PaymentStatus.PartiallyRefunded;
        var act = () => p.SetReconciliation(ReconciliationStatus.Matched, null, null, "ok");
        act.Should().NotThrow();
        p.ReconciliationStatus.Should().Be(ReconciliationStatus.Matched);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static Payment NewCaptured(decimal amount) =>
        new()
        {
            LoanId = Guid.NewGuid(),
            BorrowerId = Guid.NewGuid(),
            PaymentNumber = "VCP-X",
            Amount = amount,
            PaymentType = PaymentType.EmiPayment,
            Status = PaymentStatus.Captured,
            Receipt = "vc-emi-x",
            InitiatedAt = DateTime.UtcNow,
        };
}
