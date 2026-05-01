using VelocityCredit.Domain.Common;
using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Infrastructure.Services;

/// <summary>
/// Phase 04 §28 — Disputes reconciliation lane. Matches Razorpay
/// settlement-adjustment rows of <c>type=chargeback</c> against
/// <see cref="Dispute"/> aggregates in the local database so that the admin
/// reconciliation UI surfaces:
/// <list type="bullet">
///   <item><description>chargebacks the bank deducted but no <c>Dispute</c> exists for (operational gap),</description></item>
///   <item><description>open disputes the engine cannot find a chargeback adjustment for (informational), and</description></item>
///   <item><description>amount mismatches between the chargeback adjustment and the recorded dispute amount.</description></item>
/// </list>
/// <para>
/// Implemented as a stateless static algorithm so it can be invoked from
/// either <see cref="ReconciliationEngine"/> (for the periodic run) or from
/// admin-invoked one-shot recompute commands without the test surface having
/// to spin up the full engine.
/// </para>
/// </summary>
public static class DisputesReconciliation
{
    /// <summary>
    /// One row from a Razorpay settlement adjustment payload where
    /// <c>entity_type == 'chargeback'</c>.
    /// </summary>
    /// <param name="AdjustmentId">Razorpay's <c>adj_xxx</c> id (audit key).</param>
    /// <param name="PaymentId">The Razorpay payment id the chargeback applies to.</param>
    /// <param name="DisputeId">Razorpay <c>disp_xxx</c> id when present in the adjustment row.</param>
    /// <param name="Amount">Adjustment amount in rupees (always positive — debits are implicit on chargebacks).</param>
    /// <param name="DescribedAt">When Razorpay reported the adjustment.</param>
    public sealed record ChargebackAdjustment(
        string AdjustmentId,
        string PaymentId,
        string? DisputeId,
        decimal Amount,
        DateTimeOffset DescribedAt);

    /// <summary>Match outcome for a single chargeback / dispute pair.</summary>
    public enum DisputeMatchStatus
    {
        /// <summary>Adjustment + dispute agree on amount.</summary>
        Matched,
        /// <summary>Both sides exist but disagree on amount (&gt; ₹1.00 tolerance).</summary>
        AmountMismatch,
        /// <summary>Razorpay reported a chargeback for which no <see cref="Dispute"/> exists locally.</summary>
        MissingInDb,
        /// <summary>Local <see cref="Dispute"/> exists but no chargeback adjustment was returned.</summary>
        MissingInRazorpay,
    }

    /// <summary>One reconciled row.</summary>
    /// <param name="Status">Match result.</param>
    /// <param name="DisputeId">DB dispute id when known.</param>
    /// <param name="RazorpayPaymentId">Razorpay payment id from the adjustment / dispute.</param>
    /// <param name="RazorpayDisputeId">Razorpay dispute id when known.</param>
    /// <param name="ExpectedAmount">DB-side amount.</param>
    /// <param name="ActualAmount">Adjustment-side amount.</param>
    /// <param name="Difference">Adjustment − DB.</param>
    public sealed record DisputeMatch(
        DisputeMatchStatus Status,
        Guid? DisputeId,
        string? RazorpayPaymentId,
        string? RazorpayDisputeId,
        decimal ExpectedAmount,
        decimal ActualAmount,
        decimal Difference);

    /// <summary>Aggregate stats produced alongside the per-row matches.</summary>
    public sealed record DisputeReconciliationStats(
        int Matched,
        int AmountMismatch,
        int MissingInDb,
        int MissingInRazorpay,
        decimal TotalAdjustmentAmount,
        decimal TotalDbDisputeAmount);

    /// <summary>Tolerance (rupees) for the amount-mismatch decision.</summary>
    public const decimal AmountToleranceRupees = 1.00m;

    /// <summary>
    /// Performs the match. Pure-function: deterministic, no I/O. Inputs may
    /// be in any order; matching is by Razorpay dispute id (preferred) or
    /// payment id fallback.
    /// </summary>
    /// <param name="chargebacks">All chargeback adjustments from the period.</param>
    /// <param name="disputes">All disputes whose <see cref="Dispute.Status"/> is <see cref="DisputeStatus.Open"/> or <see cref="DisputeStatus.Lost"/>, regardless of period.</param>
    public static (IReadOnlyList<DisputeMatch> Items, DisputeReconciliationStats Stats) Match(
        IReadOnlyCollection<ChargebackAdjustment> chargebacks,
        IReadOnlyCollection<Dispute> disputes)
    {
        ArgumentNullException.ThrowIfNull(chargebacks);
        ArgumentNullException.ThrowIfNull(disputes);

        var items = new List<DisputeMatch>(chargebacks.Count + disputes.Count);

        // Index disputes by both razorpay-dispute-id (preferred match key)
        // and razorpay-payment-id (fallback when the adjustment row didn't
        // carry the dispute id).
        var byDisputeId = disputes
            .Where(d => !string.IsNullOrEmpty(d.RazorpayDisputeId))
            .GroupBy(d => d.RazorpayDisputeId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        var byPaymentRzpId = disputes
            .Where(d => d.Payment is not null && !string.IsNullOrEmpty(d.Payment.RazorpayPaymentId))
            .GroupBy(d => d.Payment!.RazorpayPaymentId!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var matchedDisputeIds = new HashSet<Guid>();
        int matched = 0, mismatch = 0, missingDb = 0, missingRzp = 0;
        decimal totalAdj = 0m, totalDb = 0m;

        foreach (var adj in chargebacks)
        {
            totalAdj += MoneyConstants.Round(adj.Amount);

            Dispute? hit = null;
            if (!string.IsNullOrEmpty(adj.DisputeId))
                byDisputeId.TryGetValue(adj.DisputeId, out hit);
            if (hit is null && !string.IsNullOrEmpty(adj.PaymentId))
                byPaymentRzpId.TryGetValue(adj.PaymentId, out hit);

            if (hit is null)
            {
                items.Add(new DisputeMatch(
                    DisputeMatchStatus.MissingInDb,
                    DisputeId: null,
                    RazorpayPaymentId: adj.PaymentId,
                    RazorpayDisputeId: adj.DisputeId,
                    ExpectedAmount: 0m,
                    ActualAmount: MoneyConstants.Round(adj.Amount),
                    Difference: MoneyConstants.Round(adj.Amount)));
                missingDb++;
                continue;
            }

            matchedDisputeIds.Add(hit.Id);
            var diff = MoneyConstants.Round(adj.Amount - hit.Amount);
            var status = Math.Abs(diff) <= AmountToleranceRupees
                ? DisputeMatchStatus.Matched
                : DisputeMatchStatus.AmountMismatch;

            items.Add(new DisputeMatch(
                Status: status,
                DisputeId: hit.Id,
                RazorpayPaymentId: hit.Payment?.RazorpayPaymentId ?? adj.PaymentId,
                RazorpayDisputeId: hit.RazorpayDisputeId,
                ExpectedAmount: MoneyConstants.Round(hit.Amount),
                ActualAmount: MoneyConstants.Round(adj.Amount),
                Difference: diff));

            if (status == DisputeMatchStatus.Matched) matched++;
            else mismatch++;
        }

        foreach (var dispute in disputes)
        {
            totalDb += MoneyConstants.Round(dispute.Amount);
            if (matchedDisputeIds.Contains(dispute.Id))
                continue;

            items.Add(new DisputeMatch(
                Status: DisputeMatchStatus.MissingInRazorpay,
                DisputeId: dispute.Id,
                RazorpayPaymentId: dispute.Payment?.RazorpayPaymentId,
                RazorpayDisputeId: dispute.RazorpayDisputeId,
                ExpectedAmount: MoneyConstants.Round(dispute.Amount),
                ActualAmount: 0m,
                Difference: MoneyConstants.Round(-dispute.Amount)));
            missingRzp++;
        }

        return (items, new DisputeReconciliationStats(
            Matched: matched,
            AmountMismatch: mismatch,
            MissingInDb: missingDb,
            MissingInRazorpay: missingRzp,
            TotalAdjustmentAmount: MoneyConstants.Round(totalAdj),
            TotalDbDisputeAmount: MoneyConstants.Round(totalDb)));
    }
}
