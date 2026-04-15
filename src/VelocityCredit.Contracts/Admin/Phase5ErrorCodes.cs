namespace VelocityCredit.Contracts.Admin;

/// <summary>
/// Constants for Phase 5 error codes used in API error responses.
/// These error codes appear in the <see cref="Common.ApiResponse{T}.Errors"/> collection.
/// </summary>
public static class Phase5ErrorCodes
{
    /// <summary>Reconciliation period exceeds 90 days.</summary>
    public const string ReconPeriodTooLong = "RECON_PERIOD_TOO_LONG";

    /// <summary>A reconciliation is already in progress.</summary>
    public const string ReconInProgress = "RECON_IN_PROGRESS";

    /// <summary>Batch review size exceeds 50 items.</summary>
    public const string BatchTooLarge = "BATCH_TOO_LARGE";

    /// <summary>Retry attempted on entity not in failed state.</summary>
    public const string InvalidRetryState = "INVALID_RETRY_STATE";

    /// <summary>Maximum retry attempts exceeded.</summary>
    public const string MaxRetriesExceeded = "MAX_RETRIES_EXCEEDED";

    /// <summary>Admin attempted to disable their own account.</summary>
    public const string SelfDisableForbidden = "SELF_DISABLE_FORBIDDEN";

    /// <summary>Cannot disable the last SuperAdmin.</summary>
    public const string LastSuperAdmin = "LAST_SUPERADMIN";

    /// <summary>Reconciliation item has already been resolved.</summary>
    public const string ItemAlreadyResolved = "ITEM_ALREADY_RESOLVED";

    /// <summary>Export exceeds maximum row limit of 100,000.</summary>
    public const string ExportTooLarge = "EXPORT_TOO_LARGE";

    /// <summary>Dashboard was refreshed less than 5 minutes ago.</summary>
    public const string RefreshThrottled = "REFRESH_THROTTLED";

    /// <summary>Application is not in a valid state for the requested action.</summary>
    public const string InvalidAppState = "INVALID_APP_STATE";

    /// <summary>Settlement CSV file format is invalid.</summary>
    public const string InvalidCsvFormat = "INVALID_CSV_FORMAT";

    /// <summary>Uploaded file exceeds maximum size.</summary>
    public const string FileTooLarge = "FILE_TOO_LARGE";

    /// <summary>Chart date range exceeds 2 years.</summary>
    public const string ChartRangeTooLong = "CHART_RANGE_TOO_LONG";

    /// <summary>Date range is required for this operation.</summary>
    public const string DateRangeRequired = "DATE_RANGE_REQUIRED";

    /// <summary>Application is already assigned to the specified reviewer.</summary>
    public const string AlreadyAssigned = "ALREADY_ASSIGNED";
}
