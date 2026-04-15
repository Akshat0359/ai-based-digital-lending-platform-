namespace VelocityCredit.Domain.Enums;

/// <summary>Tracks the lifecycle of a reconciliation report run.</summary>
public enum ReconciliationReportStatus
{
    /// <summary>Report created but processing has not started.</summary>
    Pending = 0,

    /// <summary>Reconciliation engine is actively matching payments.</summary>
    InProgress = 1,

    /// <summary>All matching completed successfully.</summary>
    Completed = 2,

    /// <summary>Processing failed (e.g., Razorpay API error).</summary>
    Failed = 3,
}
