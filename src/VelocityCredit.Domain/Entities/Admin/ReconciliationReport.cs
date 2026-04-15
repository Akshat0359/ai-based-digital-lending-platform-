using VelocityCredit.Domain.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Domain.Entities.Admin;

/// <summary>
/// Stores the results of a reconciliation run — matching Razorpay settlement records
/// against database Payment records for a given date range.
/// Each report is a snapshot in time, enabling historical comparison and audit.
/// State machine: Pending → InProgress → Completed | Failed.
/// </summary>
public class ReconciliationReport : BaseEntity
{
    /// <summary>Start of reconciliation period (inclusive).</summary>
    public DateOnly PeriodStart { get; private set; }

    /// <summary>End of reconciliation period (inclusive).</summary>
    public DateOnly PeriodEnd { get; private set; }

    /// <summary>Current lifecycle status of this report.</summary>
    public ReconciliationReportStatus Status { get; private set; } = ReconciliationReportStatus.Pending;

    // ── Summary Statistics ────────────────────────────────────────────────────
    public int TotalRazorpayPayments { get; private set; }
    public decimal TotalRazorpayAmount { get; private set; }
    public int TotalDbPayments { get; private set; }
    public decimal TotalDbAmount { get; private set; }
    public int MatchedCount { get; private set; }
    public decimal MatchedAmount { get; private set; }
    public int UnmatchedInRazorpayCount { get; private set; }
    public decimal UnmatchedInRazorpayAmount { get; private set; }
    public int MissingInRazorpayCount { get; private set; }
    public decimal MissingInRazorpayAmount { get; private set; }
    public int AmountMismatchCount { get; private set; }

    /// <summary>Admin user ID who initiated the reconciliation.</summary>
    public Guid GeneratedBy { get; private set; }

    public DateTimeOffset? StartedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }

    /// <summary>Error details if Status == Failed.</summary>
    public string? ErrorMessage { get; private set; }

    /// <summary>JSON array of Razorpay settlement IDs included in this report.</summary>
    public string? RazorpaySettlementIds { get; private set; }

    // ── Navigation ────────────────────────────────────────────────────────────
    public ICollection<ReconciliationItem> Items { get; private set; } = [];

    // Private constructor for EF Core
    private ReconciliationReport() { }

    /// <summary>Creates a new reconciliation report with Status = Pending.</summary>
    public static ReconciliationReport Create(
        DateOnly periodStart, DateOnly periodEnd, Guid generatedBy)
    {
        if (periodEnd < periodStart)
            throw new ArgumentException("Period end must be on or after period start.");
        if (periodEnd.DayNumber - periodStart.DayNumber >= 90)
            throw new ArgumentException("Reconciliation period cannot exceed 90 days.");
        if (periodEnd > DateOnly.FromDateTime(DateTime.UtcNow))
            throw new ArgumentException("Period end cannot be in the future.");
        if (generatedBy == Guid.Empty)
            throw new ArgumentException("GeneratedBy is required.", nameof(generatedBy));

        return new ReconciliationReport
        {
            PeriodStart = periodStart,
            PeriodEnd = periodEnd,
            GeneratedBy = generatedBy,
            Status = ReconciliationReportStatus.Pending,
        };
    }

    /// <summary>Transitions Pending → InProgress.</summary>
    public void MarkInProgress()
    {
        if (Status != ReconciliationReportStatus.Pending)
            throw new InvalidOperationException(
                $"Cannot start reconciliation from status '{Status}'.");

        Status = ReconciliationReportStatus.InProgress;
        StartedAt = DateTimeOffset.UtcNow;
    }

    /// <summary>Transitions InProgress → Completed with summary statistics.</summary>
    public void Complete(ReconciliationStats stats)
    {
        ArgumentNullException.ThrowIfNull(stats);

        if (Status != ReconciliationReportStatus.InProgress)
            throw new InvalidOperationException(
                $"Cannot complete reconciliation from status '{Status}'.");

        Status = ReconciliationReportStatus.Completed;
        TotalRazorpayPayments = stats.TotalRazorpayPayments;
        TotalRazorpayAmount = MoneyConstants.Round(stats.TotalRazorpayAmount);
        TotalDbPayments = stats.TotalDbPayments;
        TotalDbAmount = MoneyConstants.Round(stats.TotalDbAmount);
        MatchedCount = stats.MatchedCount;
        MatchedAmount = MoneyConstants.Round(stats.MatchedAmount);
        UnmatchedInRazorpayCount = stats.UnmatchedInRazorpayCount;
        UnmatchedInRazorpayAmount = MoneyConstants.Round(stats.UnmatchedInRazorpayAmount);
        MissingInRazorpayCount = stats.MissingInRazorpayCount;
        MissingInRazorpayAmount = MoneyConstants.Round(stats.MissingInRazorpayAmount);
        AmountMismatchCount = stats.AmountMismatchCount;
        RazorpaySettlementIds = stats.RazorpaySettlementIds;
        CompletedAt = DateTimeOffset.UtcNow;
    }

    /// <summary>Transitions InProgress → Failed.</summary>
    public void MarkFailed(string errorMessage)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(errorMessage);

        if (Status != ReconciliationReportStatus.InProgress)
            throw new InvalidOperationException(
                $"Cannot fail reconciliation from status '{Status}'.");

        Status = ReconciliationReportStatus.Failed;
        ErrorMessage = errorMessage;
        CompletedAt = DateTimeOffset.UtcNow;
    }
}

/// <summary>Parameter object for completing a reconciliation report with summary stats.</summary>
public sealed record ReconciliationStats(
    int TotalRazorpayPayments,
    decimal TotalRazorpayAmount,
    int TotalDbPayments,
    decimal TotalDbAmount,
    int MatchedCount,
    decimal MatchedAmount,
    int UnmatchedInRazorpayCount,
    decimal UnmatchedInRazorpayAmount,
    int MissingInRazorpayCount,
    decimal MissingInRazorpayAmount,
    int AmountMismatchCount,
    string? RazorpaySettlementIds = null);
