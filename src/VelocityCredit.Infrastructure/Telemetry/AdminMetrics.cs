using System.Diagnostics.Metrics;

namespace VelocityCredit.Infrastructure.Telemetry;

/// <summary>
/// OpenTelemetry metrics instrumentation for Phase 5 admin operations.
/// Tracks dashboard, reconciliation, audit, batch review, retry, and export metrics.
/// </summary>
public sealed class AdminMetrics
{
    public const string MeterName = "VelocityCredit.Admin";

    // Dashboard
    private readonly Counter<long> _dashboardRequests;
    private readonly Histogram<double> _dashboardRefreshDurationMs;

    // Reconciliation
    private readonly Counter<long> _reconciliationRuns;
    private readonly Histogram<double> _reconciliationDurationMs;
    private readonly Counter<long> _reconciliationItemsProcessed;

    // Audit
    private readonly Counter<long> _auditEntries;

    // Batch review
    private readonly Histogram<double> _batchReviewSize;
    private readonly Histogram<double> _batchReviewDurationMs;

    // Retries
    private readonly Counter<long> _disbursementRetries;
    private readonly Counter<long> _notificationRetries;

    // User management
    private readonly Counter<long> _userStatusToggles;

    // Exports
    private readonly Counter<long> _exportsGenerated;

    public AdminMetrics(IMeterFactory meterFactory)
    {
        var meter = meterFactory.Create(MeterName);

        _dashboardRequests = meter.CreateCounter<long>(
            "velocity.admin.dashboard.requests",
            description: "Total dashboard stat requests");

        _dashboardRefreshDurationMs = meter.CreateHistogram<double>(
            "velocity.admin.dashboard.refresh_duration_ms",
            unit: "ms",
            description: "Time to refresh dashboard snapshot");

        _reconciliationRuns = meter.CreateCounter<long>(
            "velocity.admin.reconciliation.runs",
            description: "Reconciliation reports executed");

        _reconciliationDurationMs = meter.CreateHistogram<double>(
            "velocity.admin.reconciliation.duration_ms",
            unit: "ms",
            description: "End-to-end reconciliation duration");

        _reconciliationItemsProcessed = meter.CreateCounter<long>(
            "velocity.admin.reconciliation.items_processed",
            description: "Reconciliation items by match status");

        _auditEntries = meter.CreateCounter<long>(
            "velocity.admin.audit.entries",
            description: "Admin audit log entries created");

        _batchReviewSize = meter.CreateHistogram<double>(
            "velocity.admin.batch_review.size",
            description: "Number of applications per batch review");

        _batchReviewDurationMs = meter.CreateHistogram<double>(
            "velocity.admin.batch_review.duration_ms",
            unit: "ms",
            description: "Batch review processing time");

        _disbursementRetries = meter.CreateCounter<long>(
            "velocity.admin.retry.disbursement",
            description: "Disbursement retry attempts");

        _notificationRetries = meter.CreateCounter<long>(
            "velocity.admin.retry.notification",
            description: "Notification retry attempts");

        _userStatusToggles = meter.CreateCounter<long>(
            "velocity.admin.user.status_toggle",
            description: "User enable/disable actions");

        _exportsGenerated = meter.CreateCounter<long>(
            "velocity.admin.export.generated",
            description: "Export files generated");
    }

    public void RecordDashboardRequest(bool cached)
        => _dashboardRequests.Add(1,
            new KeyValuePair<string, object?>("cached", cached));

    public void RecordDashboardRefreshDuration(double durationMs)
        => _dashboardRefreshDurationMs.Record(durationMs);

    public void RecordReconciliationRun(string status)
        => _reconciliationRuns.Add(1,
            new KeyValuePair<string, object?>("status", status));

    public void RecordReconciliationDuration(double durationMs)
        => _reconciliationDurationMs.Record(durationMs);

    public void RecordReconciliationItems(string matchStatus, long count)
        => _reconciliationItemsProcessed.Add(count,
            new KeyValuePair<string, object?>("match_status", matchStatus));

    public void RecordAuditEntry(string action, bool success)
        => _auditEntries.Add(1,
            new KeyValuePair<string, object?>("action", action),
            new KeyValuePair<string, object?>("success", success));

    public void RecordBatchReviewSize(int size)
        => _batchReviewSize.Record(size);

    public void RecordBatchReviewDuration(double durationMs)
        => _batchReviewDurationMs.Record(durationMs);

    public void RecordDisbursementRetry(string outcome)
        => _disbursementRetries.Add(1,
            new KeyValuePair<string, object?>("outcome", outcome));

    public void RecordNotificationRetry(string outcome)
        => _notificationRetries.Add(1,
            new KeyValuePair<string, object?>("outcome", outcome));

    public void RecordUserStatusToggle(string action)
        => _userStatusToggles.Add(1,
            new KeyValuePair<string, object?>("action", action));

    public void RecordExportGenerated(string exportType)
        => _exportsGenerated.Add(1,
            new KeyValuePair<string, object?>("type", exportType));
}
