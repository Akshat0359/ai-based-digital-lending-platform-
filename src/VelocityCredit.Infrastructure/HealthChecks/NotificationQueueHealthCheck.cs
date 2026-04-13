using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Infrastructure.HealthChecks;

/// <summary>
/// Health check that monitors the notification queue depth.
/// Alerts when queued notifications exceed the configured threshold,
/// indicating the notification processor may be falling behind.
/// </summary>
public sealed class NotificationQueueHealthCheck : IHealthCheck
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<NotificationQueueHealthCheck> _logger;

    /// <summary>
    /// Maximum number of queued notifications before the check reports degraded health.
    /// </summary>
    public const int DegradedThreshold = 500;

    /// <summary>
    /// Maximum number of queued notifications before the check reports unhealthy.
    /// </summary>
    public const int UnhealthyThreshold = 1000;

    public NotificationQueueHealthCheck(
        IUnitOfWork unitOfWork,
        ILogger<NotificationQueueHealthCheck> logger)
    {
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var queuedCount = await _unitOfWork.Notifications
                .CountByStatusAsync(NotificationStatus.Queued, cancellationToken);

            var data = new Dictionary<string, object>
            {
                ["QueuedNotifications"] = queuedCount,
                ["DegradedThreshold"] = DegradedThreshold,
                ["UnhealthyThreshold"] = UnhealthyThreshold
            };

            if (queuedCount >= UnhealthyThreshold)
            {
                _logger.LogWarning(
                    "Notification queue depth is critically high: {QueuedCount}", queuedCount);
                return HealthCheckResult.Unhealthy(
                    $"Notification queue has {queuedCount} items (threshold: {UnhealthyThreshold}).",
                    data: data);
            }

            if (queuedCount >= DegradedThreshold)
            {
                _logger.LogWarning(
                    "Notification queue depth is elevated: {QueuedCount}", queuedCount);
                return HealthCheckResult.Degraded(
                    $"Notification queue has {queuedCount} items (threshold: {DegradedThreshold}).",
                    data: data);
            }

            return HealthCheckResult.Healthy(
                $"Notification queue depth is normal ({queuedCount} items).",
                data: data);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to check notification queue depth");
            return HealthCheckResult.Unhealthy(
                "Failed to check notification queue depth.", ex);
        }
    }
}
