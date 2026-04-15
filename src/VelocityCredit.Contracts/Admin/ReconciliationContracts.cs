using VelocityCredit.Contracts.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Contracts.Admin;

/// <summary>
/// Summary view of a reconciliation report for list display.
/// </summary>
public record ReconciliationReportSummaryDto
{
    /// <summary>Unique identifier of the reconciliation report.</summary>
    public Guid Id { get; init; }

    /// <summary>Start date of the reconciliation period.</summary>
    public DateOnly PeriodStart { get; init; }

    /// <summary>End date of the reconciliation period.</summary>
    public DateOnly PeriodEnd { get; init; }

    /// <summary>Current processing status of the report.</summary>
    public ReconciliationReportStatus Status { get; init; }

    /// <summary>Total number of payments evaluated.</summary>
    public int TotalPayments { get; init; }

    /// <summary>Number of payments that matched successfully.</summary>
    public int MatchedCount { get; init; }

    /// <summary>Number of unmatched payments.</summary>
    public int UnmatchedCount { get; init; }

    /// <summary>Number of payments missing from the gateway.</summary>
    public int MissingCount { get; init; }

    /// <summary>Number of payments with amount mismatches.</summary>
    public int MismatchedCount { get; init; }

    /// <summary>Match rate as a percentage.</summary>
    public decimal MatchRate { get; init; }

    /// <summary>Admin user who initiated the reconciliation.</summary>
    public string InitiatedBy { get; init; } = null!;

    /// <summary>Timestamp when the report was created.</summary>
    public DateTime CreatedAt { get; init; }

    /// <summary>Timestamp when processing completed, if finished.</summary>
    public DateTime? CompletedAt { get; init; }
}

/// <summary>
/// Detailed reconciliation report including individual line items.
/// </summary>
public record ReconciliationReportDetailDto
{
    /// <summary>Unique identifier of the reconciliation report.</summary>
    public Guid Id { get; init; }

    /// <summary>Start date of the reconciliation period.</summary>
    public DateOnly PeriodStart { get; init; }

    /// <summary>End date of the reconciliation period.</summary>
    public DateOnly PeriodEnd { get; init; }

    /// <summary>Current processing status of the report.</summary>
    public ReconciliationReportStatus Status { get; init; }

    /// <summary>Admin user who initiated the reconciliation.</summary>
    public string InitiatedBy { get; init; } = null!;

    /// <summary>Timestamp when the report was created.</summary>
    public DateTime CreatedAt { get; init; }

    /// <summary>Timestamp when processing completed, if finished.</summary>
    public DateTime? CompletedAt { get; init; }

    /// <summary>Total number of payments evaluated.</summary>
    public int TotalPayments { get; init; }

    /// <summary>Number of payments that matched successfully.</summary>
    public int MatchedCount { get; init; }

    /// <summary>Number of unmatched payments.</summary>
    public int UnmatchedCount { get; init; }

    /// <summary>Number of payments missing from the gateway.</summary>
    public int MissingCount { get; init; }

    /// <summary>Number of payments with amount mismatches.</summary>
    public int MismatchedCount { get; init; }

    /// <summary>Total monetary amount processed in this report.</summary>
    public decimal TotalAmountProcessed { get; init; }

    /// <summary>Total monetary amount of mismatched items.</summary>
    public decimal TotalAmountMismatched { get; init; }

    /// <summary>Match rate as a percentage.</summary>
    public decimal MatchRate { get; init; }

    /// <summary>Paginated list of reconciliation line items.</summary>
    public PagedResult<ReconciliationItemDto> Items { get; init; } = null!;
}

/// <summary>
/// Individual reconciliation line item comparing internal and gateway records.
/// </summary>
public record ReconciliationItemDto
{
    /// <summary>Unique identifier of this line item.</summary>
    public Guid Id { get; init; }

    /// <summary>Internal payment identifier, if found.</summary>
    public Guid? PaymentId { get; init; }

    /// <summary>Razorpay payment identifier, if found.</summary>
    public string? RazorpayPaymentId { get; init; }

    /// <summary>Razorpay order identifier, if found.</summary>
    public string? RazorpayOrderId { get; init; }

    /// <summary>Result of the matching operation.</summary>
    public ReconciliationMatchStatus MatchStatus { get; init; }

    /// <summary>Amount recorded in the internal system.</summary>
    public decimal? InternalAmount { get; init; }

    /// <summary>Amount recorded in Razorpay.</summary>
    public decimal? RazorpayAmount { get; init; }

    /// <summary>Absolute difference between internal and gateway amounts.</summary>
    public decimal? AmountDifference { get; init; }

    /// <summary>Human-readable reason for the mismatch.</summary>
    public string? MismatchReason { get; init; }

    /// <summary>Current resolution status, if any.</summary>
    public ReconciliationResolution? Resolution { get; init; }

    /// <summary>Admin user who resolved this item.</summary>
    public string? ResolvedBy { get; init; }

    /// <summary>Timestamp when this item was resolved.</summary>
    public DateTime? ResolvedAt { get; init; }

    /// <summary>Additional notes about the resolution.</summary>
    public string? ResolutionNotes { get; init; }
}

/// <summary>
/// Request to trigger a new reconciliation run for a date range.
/// </summary>
public record RunReconciliationRequest
{
    /// <summary>Start date of the period to reconcile.</summary>
    public DateOnly PeriodStart { get; init; }

    /// <summary>End date of the period to reconcile.</summary>
    public DateOnly PeriodEnd { get; init; }

    /// <summary>Whether to include settlement data from the gateway.</summary>
    public bool IncludeSettlementData { get; init; } = true;
}

/// <summary>
/// Result of initiating a reconciliation run.
/// </summary>
public record ReconciliationRunResultDto
{
    /// <summary>Identifier of the created reconciliation report.</summary>
    public Guid ReportId { get; init; }

    /// <summary>Initial status of the reconciliation run.</summary>
    public ReconciliationReportStatus Status { get; init; }

    /// <summary>Estimated time when the run will complete.</summary>
    public DateTime EstimatedCompletionAt { get; init; }
}

/// <summary>
/// Request to resolve a reconciliation item with a specific resolution.
/// </summary>
public record ResolveReconciliationItemRequest
{
    /// <summary>Resolution to apply to the item.</summary>
    public ReconciliationResolution Resolution { get; init; }

    /// <summary>Optional notes explaining the resolution.</summary>
    public string? Notes { get; init; }
}

/// <summary>
/// Result of resolving a reconciliation item.
/// </summary>
public record ResolveReconciliationItemResultDto
{
    /// <summary>Identifier of the resolved item.</summary>
    public Guid Id { get; init; }

    /// <summary>Match status of the item.</summary>
    public ReconciliationMatchStatus MatchStatus { get; init; }

    /// <summary>Applied resolution.</summary>
    public ReconciliationResolution Resolution { get; init; }

    /// <summary>Admin user who resolved the item.</summary>
    public string ResolvedBy { get; init; } = null!;

    /// <summary>Timestamp when the item was resolved.</summary>
    public DateTime ResolvedAt { get; init; }

    /// <summary>Notes provided during resolution.</summary>
    public string? Notes { get; init; }
}

/// <summary>
/// Result of uploading a settlement file for reconciliation.
/// </summary>
public record SettlementUploadResultDto
{
    /// <summary>Identifier of the upload batch.</summary>
    public Guid UploadId { get; init; }

    /// <summary>Total number of rows in the uploaded file.</summary>
    public int TotalRows { get; init; }

    /// <summary>Number of rows successfully processed.</summary>
    public int ValidRows { get; init; }

    /// <summary>Number of rows skipped due to errors.</summary>
    public int SkippedRows { get; init; }

    /// <summary>Warnings encountered during processing.</summary>
    public string[] Warnings { get; init; } = [];
}
