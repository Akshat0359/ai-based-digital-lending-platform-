using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Domain.Common;
using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Infrastructure.Options;
using VelocityCredit.Infrastructure.Services.Razorpay;

namespace VelocityCredit.Infrastructure.Services;

/// <summary>
/// Orchestrates the reconciliation algorithm that matches Razorpay settlement
/// records against database Payment records for a given date range.
/// </summary>
public class ReconciliationEngine : IReconciliationEngine
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IRazorpaySettlementService _settlementService;
    private readonly IRazorpayChargebackSource _chargebackSource;
    private readonly ReconciliationOptions _options;
    private readonly ILogger<ReconciliationEngine> _logger;

    public ReconciliationEngine(
        IUnitOfWork unitOfWork,
        IRazorpaySettlementService settlementService,
        IRazorpayChargebackSource chargebackSource,
        IOptions<ReconciliationOptions> options,
        ILogger<ReconciliationEngine> logger)
    {
        _unitOfWork = unitOfWork;
        _settlementService = settlementService;
        _chargebackSource = chargebackSource;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<ReconciliationResult> RunAsync(
        DateOnly periodStart,
        DateOnly periodEnd,
        Guid generatedBy,
        CancellationToken ct = default)
    {
        _logger.LogInformation(
            "Starting reconciliation for period {Start} to {End}, initiated by {UserId}",
            periodStart, periodEnd, generatedBy);

        var report = ReconciliationReport.Create(periodStart, periodEnd, generatedBy);
        report.MarkInProgress();

        await _unitOfWork.ReconciliationReports.AddAsync(report, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        try
        {
            var settlements = await _settlementService.GetSettlementsAsync(
                periodStart, periodEnd, ct);

            var dbPayments = await FetchCapturedPaymentsAsync(
                periodStart, periodEnd, ct);

            var (items, stats) = MatchSettlementsToPayments(
                report.Id, settlements, dbPayments);

            // Phase 04 §28 — disputes reconciliation lane. Run alongside the
            // payments lane so a single report carries both. The chargeback
            // source is currently a stub (returns 0 rows); Open/Lost disputes
            // will surface as MissingInRazorpay until the real Razorpay
            // adjustments integration replaces the stub.
            var disputesItems = await RunDisputesLaneAsync(report.Id, periodStart, periodEnd, ct);
            if (disputesItems.Count > 0)
            {
                items.AddRange(disputesItems);
            }

            if (items.Count > 0)
            {
                await _unitOfWork.ReconciliationItems.AddRangeAsync(items, ct);
            }

            var settlementIds = settlements
                .Select(s => s.SettlementId)
                .Where(id => !string.IsNullOrEmpty(id))
                .Distinct()
                .ToList();

            var fullStats = stats with
            {
                RazorpaySettlementIds = settlementIds.Count > 0
                    ? JsonSerializer.Serialize(settlementIds)
                    : null,
            };

            report.Complete(fullStats);
            await _unitOfWork.SaveChangesAsync(ct);

            _logger.LogInformation(
                "Reconciliation completed: ReportId={ReportId}, Matched={Matched}, " +
                "UnmatchedInRazorpay={Unmatched}, MissingInRazorpay={Missing}, " +
                "AmountMismatch={Mismatch}",
                report.Id, stats.MatchedCount, stats.UnmatchedInRazorpayCount,
                stats.MissingInRazorpayCount, stats.AmountMismatchCount);

            return new ReconciliationResult(
                report.Id,
                stats.MatchedCount,
                stats.UnmatchedInRazorpayCount,
                stats.MissingInRazorpayCount,
                stats.AmountMismatchCount,
                stats.TotalRazorpayAmount,
                stats.TotalDbAmount);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Reconciliation failed for report {ReportId}", report.Id);

            report.MarkFailed(ex.Message);
            await _unitOfWork.SaveChangesAsync(ct);

            throw;
        }
    }

    /// <summary>
    /// Fetches captured/refunded payments in the given date range via
    /// <see cref="IPaymentRepository.GetCapturedInRangeAsync"/>. The query uses
    /// an inclusive UTC range covering the entire <paramref name="periodEnd"/> day.
    /// </summary>
    private async Task<IReadOnlyList<Payment>> FetchCapturedPaymentsAsync(
        DateOnly periodStart, DateOnly periodEnd, CancellationToken ct)
    {
        var fromUtc = periodStart.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var toUtc = periodEnd.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc);

        var payments = await _unitOfWork.Payments.GetCapturedInRangeAsync(fromUtc, toUtc, ct);

        _logger.LogInformation(
            "Fetched {Count} captured payments for reconciliation period {Start}–{End}",
            payments.Count, periodStart, periodEnd);

        return payments;
    }

    /// <summary>
    /// Matches settlement entries against DB payments by RazorpayPaymentId.
    /// Amount tolerance for Matched vs AmountMismatch is enforced in the domain
    /// entity (<see cref="ReconciliationItem.CreateMatched"/>); the configured
    /// <see cref="ReconciliationOptions.AmountToleranceInRupees"/> should be wired
    /// into the domain when the tolerance needs to be configurable at runtime.
    /// Returns reconciliation items and aggregate statistics.
    /// </summary>
    private static (List<ReconciliationItem> Items, ReconciliationStats Stats) MatchSettlementsToPayments(
        Guid reportId,
        IReadOnlyList<RazorpaySettlementEntry> settlements,
        IReadOnlyList<Payment> dbPayments)
    {
        var items = new List<ReconciliationItem>();
        var dbLookup = dbPayments
            .Where(p => !string.IsNullOrEmpty(p.RazorpayPaymentId))
            .ToDictionary(p => p.RazorpayPaymentId!, StringComparer.OrdinalIgnoreCase);

        var matchedDbIds = new HashSet<Guid>();
        int matched = 0, unmatched = 0, mismatch = 0;
        decimal matchedAmount = 0m, unmatchedAmount = 0m;

        foreach (var settlement in settlements)
        {
            if (dbLookup.TryGetValue(settlement.PaymentId, out var dbPayment))
            {
                matchedDbIds.Add(dbPayment.Id);

                var item = ReconciliationItem.CreateMatched(
                    reportId,
                    dbPayment.Id,
                    settlement.PaymentId,
                    settlement.SettlementId,
                    dbPayment.Amount,
                    settlement.Amount,
                    settlement.Fee,
                    settlement.Tax,
                    dbPayment.PaymentNumber,
                    loanNumber: null,
                    borrowerName: null);

                items.Add(item);

                if (item.MatchStatus == ReconciliationMatchStatus.AmountMismatch)
                    mismatch++;
                else
                {
                    matched++;
                    matchedAmount += MoneyConstants.Round(settlement.Amount);
                }
            }
            else
            {
                items.Add(ReconciliationItem.CreateUnmatchedInRazorpay(
                    reportId,
                    settlement.PaymentId,
                    settlement.SettlementId,
                    settlement.Amount,
                    settlement.Fee,
                    settlement.Tax));

                unmatched++;
                unmatchedAmount += MoneyConstants.Round(settlement.Amount);
            }
        }

        // DB payments not found in Razorpay settlements
        var missingPayments = dbPayments
            .Where(p => !matchedDbIds.Contains(p.Id))
            .ToList();

        decimal missingAmount = 0m;
        foreach (var payment in missingPayments)
        {
            items.Add(ReconciliationItem.CreateMissingInRazorpay(
                reportId,
                payment.Id,
                payment.Amount,
                payment.PaymentNumber,
                loanNumber: null,
                borrowerName: null));

            missingAmount += MoneyConstants.Round(payment.Amount);
        }

        var totalRazorpayAmount = MoneyConstants.Round(
            settlements.Sum(s => s.Amount));
        var totalDbAmount = MoneyConstants.Round(
            dbPayments.Sum(p => p.Amount));

        var stats = new ReconciliationStats(
            TotalRazorpayPayments: settlements.Count,
            TotalRazorpayAmount: totalRazorpayAmount,
            TotalDbPayments: dbPayments.Count,
            TotalDbAmount: totalDbAmount,
            MatchedCount: matched,
            MatchedAmount: matchedAmount,
            UnmatchedInRazorpayCount: unmatched,
            UnmatchedInRazorpayAmount: unmatchedAmount,
            MissingInRazorpayCount: missingPayments.Count,
            MissingInRazorpayAmount: missingAmount,
            AmountMismatchCount: mismatch);

        return (items, stats);
    }

    /// <summary>
    /// Phase 04 §28 — runs the disputes reconciliation lane and returns the
    /// items to be persisted alongside the payments lane. Any exception is
    /// logged and swallowed so a chargeback-source fault does not fail the
    /// whole reconciliation report (the payments lane has its own value).
    /// </summary>
    private async Task<List<ReconciliationItem>> RunDisputesLaneAsync(
        Guid reportId,
        DateOnly periodStart,
        DateOnly periodEnd,
        CancellationToken ct)
    {
        try
        {
            var chargebacks = await _chargebackSource.GetChargebacksAsync(periodStart, periodEnd, ct);

            // Pull all currently-actionable disputes (Open + Lost). Razorpay can
            // raise a chargeback for a Won dispute too, but the engine's job is
            // to spotlight discrepancies on actionable items.
            var (open, _) = await _unitOfWork.Disputes.ListAsync(
                status: DisputeStatus.Open,
                raisedFrom: null,
                raisedTo: null,
                pageNumber: 1,
                pageSize: int.MaxValue,
                cancellationToken: ct);
            var (lost, _) = await _unitOfWork.Disputes.ListAsync(
                status: DisputeStatus.Lost,
                raisedFrom: null,
                raisedTo: null,
                pageNumber: 1,
                pageSize: int.MaxValue,
                cancellationToken: ct);
            var disputes = open.Concat(lost).ToList();

            var (matches, stats) = DisputesReconciliation.Match(chargebacks, disputes);

            var items = new List<ReconciliationItem>(matches.Count);
            foreach (var m in matches)
            {
                var status = m.Status switch
                {
                    DisputesReconciliation.DisputeMatchStatus.Matched
                        => ReconciliationMatchStatus.Matched,
                    DisputesReconciliation.DisputeMatchStatus.AmountMismatch
                        => ReconciliationMatchStatus.AmountMismatch,
                    DisputesReconciliation.DisputeMatchStatus.MissingInDb
                        => ReconciliationMatchStatus.UnmatchedInRazorpay,
                    DisputesReconciliation.DisputeMatchStatus.MissingInRazorpay
                        => ReconciliationMatchStatus.MissingInRazorpay,
                    _ => ReconciliationMatchStatus.AmountMismatch,
                };

                // Walk the chargebacks list to recover the adj_id for the marker.
                var adj = chargebacks.FirstOrDefault(c =>
                    (m.RazorpayDisputeId is not null && c.DisputeId == m.RazorpayDisputeId)
                    || (m.RazorpayPaymentId is not null && c.PaymentId == m.RazorpayPaymentId));

                items.Add(ReconciliationItem.CreateDisputeLane(
                    reportId: reportId,
                    status: status,
                    paymentDbId: null, // Dispute → Payment join not denormalised here.
                    razorpayPaymentId: m.RazorpayPaymentId,
                    razorpayDisputeId: m.RazorpayDisputeId,
                    adjustmentId: adj?.AdjustmentId,
                    expectedAmount: m.ExpectedAmount,
                    actualAmount: m.ActualAmount,
                    difference: m.Difference,
                    paymentNumber: null));
            }

            _logger.LogInformation(
                "Disputes reconciliation lane: matched={Matched}, mismatched={Mismatch}, " +
                "chargebackWithoutDispute={MissingInDb}, disputeWithoutChargeback={MissingInRzp}",
                stats.Matched, stats.AmountMismatch, stats.MissingInDb, stats.MissingInRazorpay);

            return items;
        }
        catch (Exception ex)
        {
            // Never fail the whole report if the disputes lane misbehaves. The
            // payments lane still has standalone value and the operator will see
            // the warning in the logs for follow-up.
            _logger.LogWarning(ex,
                "Disputes reconciliation lane failed for report {ReportId}; " +
                "continuing with payments lane only.", reportId);
            return new List<ReconciliationItem>();
        }
    }
}
