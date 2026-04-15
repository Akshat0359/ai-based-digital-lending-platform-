namespace VelocityCredit.Application.Abstractions;

/// <summary>
/// Orchestrates the three-pass reconciliation algorithm that matches
/// Razorpay settlement records against database Payment records.
/// </summary>
public interface IReconciliationEngine
{
    /// <summary>
    /// Runs reconciliation for the specified period.
    /// Creates a ReconciliationReport, fetches settlements, matches payments,
    /// and returns summary statistics.
    /// </summary>
    Task<ReconciliationResult> RunAsync(
        DateOnly periodStart,
        DateOnly periodEnd,
        Guid generatedBy,
        CancellationToken ct = default);
}

/// <summary>Summary of a reconciliation run.</summary>
public sealed record ReconciliationResult(
    Guid ReportId,
    int MatchedCount,
    int UnmatchedInRazorpayCount,
    int MissingInRazorpayCount,
    int AmountMismatchCount,
    decimal TotalRazorpayAmount,
    decimal TotalDbAmount);
