using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;

namespace VelocityCredit.Infrastructure.HealthChecks;

/// <summary>
/// Health check that monitors the freshness of the dashboard snapshot.
/// Reports degraded health if the latest snapshot is more than 24 hours old,
/// indicating the DashboardSnapshotJob may have failed.
/// </summary>
public sealed class DashboardSnapshotFreshnessCheck : IHealthCheck
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ITimeProvider _timeProvider;
    private readonly ILogger<DashboardSnapshotFreshnessCheck> _logger;

    /// <summary>
    /// Maximum age (in hours) before the snapshot is considered stale.
    /// </summary>
    public const int StaleThresholdHours = 24;

    /// <summary>
    /// Maximum age (in hours) before the check reports unhealthy.
    /// </summary>
    public const int UnhealthyThresholdHours = 72;

    public DashboardSnapshotFreshnessCheck(
        IUnitOfWork unitOfWork,
        ITimeProvider timeProvider,
        ILogger<DashboardSnapshotFreshnessCheck> logger)
    {
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var snapshot = await _unitOfWork.DashboardSnapshots
                .GetLatestAsync(cancellationToken);

            var data = new Dictionary<string, object>
            {
                ["StaleThresholdHours"] = StaleThresholdHours,
                ["UnhealthyThresholdHours"] = UnhealthyThresholdHours
            };

            if (snapshot is null)
            {
                data["SnapshotExists"] = false;
                return HealthCheckResult.Degraded(
                    "No dashboard snapshot exists. Waiting for DashboardSnapshotJob to run.",
                    data: data);
            }

            var ageHours = (_timeProvider.UtcNow - snapshot.GeneratedAt.UtcDateTime).TotalHours;
            data["SnapshotExists"] = true;
            data["SnapshotDate"] = snapshot.SnapshotDate.ToString("yyyy-MM-dd");
            data["SnapshotAgeHours"] = Math.Round(ageHours, 1);

            if (ageHours >= UnhealthyThresholdHours)
            {
                _logger.LogWarning(
                    "Dashboard snapshot is critically stale: {AgeHours:F1} hours old",
                    ageHours);
                return HealthCheckResult.Unhealthy(
                    $"Dashboard snapshot is {ageHours:F1} hours old (> {UnhealthyThresholdHours}h threshold).",
                    data: data);
            }

            if (ageHours >= StaleThresholdHours)
            {
                return HealthCheckResult.Degraded(
                    $"Dashboard snapshot is {ageHours:F1} hours old (> {StaleThresholdHours}h threshold).",
                    data: data);
            }

            return HealthCheckResult.Healthy(
                $"Dashboard snapshot is fresh ({ageHours:F1} hours old).",
                data: data);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to check dashboard snapshot freshness");
            return HealthCheckResult.Unhealthy(
                "Failed to check dashboard snapshot freshness.", ex);
        }
    }
}
