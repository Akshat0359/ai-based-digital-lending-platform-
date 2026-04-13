using System.Diagnostics.Metrics;

namespace VelocityCredit.Infrastructure.Telemetry;

/// <summary>
/// OpenTelemetry metrics instrumentation for notification operations.
/// Tracks notification sending, failures, and queue depth.
/// </summary>
public sealed class NotificationMetrics
{
    public const string MeterName = "VelocityCredit.Notifications";

    private readonly Counter<long> _notificationsSent;
    private readonly Counter<long> _notificationsFailed;
    private readonly ObservableGauge<long> _queueDepth;
    private long _currentQueueDepth;

    public NotificationMetrics(IMeterFactory meterFactory)
    {
        var meter = meterFactory.Create(MeterName);

        _notificationsSent = meter.CreateCounter<long>(
            "velocity.notifications.sent",
            description: "Total notifications sent successfully");

        _notificationsFailed = meter.CreateCounter<long>(
            "velocity.notifications.failed",
            description: "Total notifications that failed to send");

        _queueDepth = meter.CreateObservableGauge(
            "velocity.notifications.queue_depth",
            observeValue: () => Interlocked.Read(ref _currentQueueDepth),
            description: "Current notification queue depth");
    }

    public void RecordNotificationSent(string channel)
        => _notificationsSent.Add(1,
            new KeyValuePair<string, object?>("channel", channel));

    public void RecordNotificationFailed(string channel)
        => _notificationsFailed.Add(1,
            new KeyValuePair<string, object?>("channel", channel));

    public void UpdateQueueDepth(long depth)
        => Interlocked.Exchange(ref _currentQueueDepth, depth);
}
