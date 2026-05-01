using FluentAssertions;
using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Infrastructure.Services;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.Services;

/// <summary>
/// Phase 04 §28 — Disputes reconciliation lane. Pure-function tests covering
/// the matching matrix (matched, amount-mismatch, missing-in-DB,
/// missing-in-Razorpay) plus the edge cases the static algorithm must handle.
/// </summary>
[Trait("Category", "Unit")]
[Trait("Feature", "Razorpay")]
public class DisputesReconciliationTests
{
    private static Dispute MakeDispute(
        Guid id, string razorpayDisputeId, string razorpayPaymentId, decimal amount,
        DisputeStatus status = DisputeStatus.Open)
    {
        // Build via the entity's public surface; Dispute.Create signature
        // varies across the codebase, so we use property setters where
        // available. The matching algorithm only inspects:
        //   Id, Amount, RazorpayDisputeId, Payment.RazorpayPaymentId
        // so we only need those wired.
        var d = new Dispute
        {
            Id = id,
            RazorpayDisputeId = razorpayDisputeId,
            Amount = amount,
            Status = status,
            Payment = new Payment
            {
                RazorpayPaymentId = razorpayPaymentId,
            },
        };
        return d;
    }

    private static DisputesReconciliation.ChargebackAdjustment Adj(
        string adjustmentId, string paymentId, string? disputeId, decimal amount) =>
        new(adjustmentId, paymentId, disputeId, amount, DateTimeOffset.UtcNow);

    [Fact]
    public void Match_pairs_by_dispute_id_first()
    {
        var disputeId = Guid.NewGuid();
        var dispute = MakeDispute(disputeId, "disp_1", "pay_1", 1000m);
        // Note: payment id intentionally does not match — proving disp_id is
        // the primary key.
        var adj = Adj("adj_1", "pay_other", "disp_1", 1000m);

        var (items, stats) = DisputesReconciliation.Match(new[] { adj }, new[] { dispute });

        items.Should().ContainSingle();
        items[0].Status.Should().Be(DisputesReconciliation.DisputeMatchStatus.Matched);
        items[0].DisputeId.Should().Be(disputeId);
        stats.Matched.Should().Be(1);
    }

    [Fact]
    public void Match_falls_back_to_payment_id_when_dispute_id_missing_on_adjustment()
    {
        var dispute = MakeDispute(Guid.NewGuid(), "disp_1", "pay_1", 1000m);
        var adj = Adj("adj_1", "pay_1", null, 1000m);

        var (items, stats) = DisputesReconciliation.Match(new[] { adj }, new[] { dispute });

        items.Should().ContainSingle();
        items[0].Status.Should().Be(DisputesReconciliation.DisputeMatchStatus.Matched);
        stats.Matched.Should().Be(1);
    }

    [Fact]
    public void Match_flags_amount_mismatch_when_difference_exceeds_one_rupee()
    {
        var dispute = MakeDispute(Guid.NewGuid(), "disp_1", "pay_1", 1000m);
        var adj = Adj("adj_1", "pay_1", "disp_1", 1100m);

        var (items, _) = DisputesReconciliation.Match(new[] { adj }, new[] { dispute });

        items[0].Status.Should().Be(DisputesReconciliation.DisputeMatchStatus.AmountMismatch);
        items[0].Difference.Should().Be(100m);
    }

    [Fact]
    public void Match_treats_sub_rupee_difference_as_matched()
    {
        var dispute = MakeDispute(Guid.NewGuid(), "disp_1", "pay_1", 1000m);
        var adj = Adj("adj_1", "pay_1", "disp_1", 1000.50m);

        var (items, _) = DisputesReconciliation.Match(new[] { adj }, new[] { dispute });

        items[0].Status.Should().Be(DisputesReconciliation.DisputeMatchStatus.Matched);
    }

    [Fact]
    public void Match_returns_missing_in_db_for_unknown_chargebacks()
    {
        var adj = Adj("adj_1", "pay_orphan", "disp_orphan", 500m);

        var (items, stats) = DisputesReconciliation.Match(
            new[] { adj }, Array.Empty<Dispute>());

        items.Should().ContainSingle();
        items[0].Status.Should().Be(DisputesReconciliation.DisputeMatchStatus.MissingInDb);
        items[0].ActualAmount.Should().Be(500m);
        items[0].ExpectedAmount.Should().Be(0m);
        stats.MissingInDb.Should().Be(1);
    }

    [Fact]
    public void Match_returns_missing_in_razorpay_for_uncovered_disputes()
    {
        var dispute = MakeDispute(Guid.NewGuid(), "disp_lonely", "pay_lonely", 700m);

        var (items, stats) = DisputesReconciliation.Match(
            Array.Empty<DisputesReconciliation.ChargebackAdjustment>(), new[] { dispute });

        items.Should().ContainSingle();
        items[0].Status.Should().Be(DisputesReconciliation.DisputeMatchStatus.MissingInRazorpay);
        items[0].ExpectedAmount.Should().Be(700m);
        items[0].ActualAmount.Should().Be(0m);
        items[0].Difference.Should().Be(-700m);
        stats.MissingInRazorpay.Should().Be(1);
    }

    [Fact]
    public void Match_does_not_double_count_disputes_paired_with_multiple_adjustments()
    {
        // A dispute matched on its first adjustment must NOT also produce a
        // missing-in-razorpay row for itself when later adjustments are
        // unmatched.
        var dispute = MakeDispute(Guid.NewGuid(), "disp_1", "pay_1", 1000m);
        var adj1 = Adj("adj_1", "pay_1", "disp_1", 1000m);
        var adj2 = Adj("adj_2", "pay_unknown", "disp_unknown", 500m);

        var (items, stats) = DisputesReconciliation.Match(new[] { adj1, adj2 }, new[] { dispute });

        items.Should().HaveCount(2);
        stats.Matched.Should().Be(1);
        stats.MissingInDb.Should().Be(1);
        stats.MissingInRazorpay.Should().Be(0);
    }

    [Fact]
    public void Match_throws_argument_null_when_inputs_are_null()
    {
        FluentActions.Invoking(() => DisputesReconciliation.Match(null!, Array.Empty<Dispute>()))
            .Should().Throw<ArgumentNullException>();

        FluentActions.Invoking(() => DisputesReconciliation.Match(
                Array.Empty<DisputesReconciliation.ChargebackAdjustment>(), null!))
            .Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Match_handles_empty_inputs_with_zero_stats()
    {
        var (items, stats) = DisputesReconciliation.Match(
            Array.Empty<DisputesReconciliation.ChargebackAdjustment>(),
            Array.Empty<Dispute>());

        items.Should().BeEmpty();
        stats.Matched.Should().Be(0);
        stats.MissingInDb.Should().Be(0);
        stats.MissingInRazorpay.Should().Be(0);
        stats.AmountMismatch.Should().Be(0);
        stats.TotalAdjustmentAmount.Should().Be(0m);
        stats.TotalDbDisputeAmount.Should().Be(0m);
    }

    [Fact]
    public void Match_aggregates_total_amounts()
    {
        var d1 = MakeDispute(Guid.NewGuid(), "disp_1", "pay_1", 100m);
        var d2 = MakeDispute(Guid.NewGuid(), "disp_2", "pay_2", 200m);
        var adj1 = Adj("adj_1", "pay_1", "disp_1", 100m);
        var adj2 = Adj("adj_2", "pay_orphan", "disp_orphan", 300m);

        var (_, stats) = DisputesReconciliation.Match(new[] { adj1, adj2 }, new[] { d1, d2 });

        stats.TotalAdjustmentAmount.Should().Be(400m);
        stats.TotalDbDisputeAmount.Should().Be(300m);
    }
}
