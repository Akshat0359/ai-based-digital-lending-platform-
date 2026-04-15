using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Infrastructure.HealthChecks;

/// <summary>
/// Health check that monitors reconciliation job execution.
/// Reports degraded health if no successful reconciliation report has been
/// generated in the last 48 hours, indicating the job may have failed.
/// </summary>
public sealed class ReconciliationJobHealthCheck : IHealthCheck
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ITimeProvider _timeProvider;
    private readonly ILogger<ReconciliationJobHealthCheck> _logger;

    /// <summary>
    /// Maximum hours since last successful reconciliation before reporting degraded.
    /// </summary>
    public const int DegradedThresholdHours = 48;

    /// <summary>
    /// Maximum hours since last successful reconciliation before reporting unhealthy.
    /// </summary>
    public const int UnhealthyThresholdHours = 96;

    public ReconciliationJobHealthCheck(
        IUnitOfWork unitOfWork,
        ITimeProvider timeProvider,
        ILogger<ReconciliationJobHealthCheck> logger)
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
            var latestCompleted = await _unitOfWork.ReconciliationReports
                .GetLatestByStatusAsync(ReconciliationReportStatus.Completed, cancellationToken);

            var data = new Dictionary<string, object>
            {
                ["DegradedThresholdHours"] = DegradedThresholdHours,
                ["UnhealthyThresholdHours"] = UnhealthyThresholdHours
            };

            if (latestCompleted is null)
            {
                data["HasCompletedReport"] = false;
                return HealthCheckResult.Degraded(
                    "No completed reconciliation report found. Reconciliation may not have been run yet.",
                    data: data);
            }

            var completedAt = latestCompleted.CompletedAt!.Value;
            var ageHours = (_timeProvider.UtcNow - completedAt.UtcDateTime).TotalHours;

            data["HasCompletedReport"] = true;
            data["LastCompletedAt"] = completedAt.ToString("O");
            data["AgeHours"] = Math.Round(ageHours, 1);
            data["PeriodStart"] = latestCompleted.PeriodStart.ToString("yyyy-MM-dd");
            data["PeriodEnd"] = latestCompleted.PeriodEnd.ToString("yyyy-MM-dd");

            if (ageHours >= UnhealthyThresholdHours)
            {
                _logger.LogWarning(
                    "Last successful reconciliation was {AgeHours:F1} hours ago",
                    ageHours);
                return HealthCheckResult.Unhealthy(
                    $"Last reconciliation was {ageHours:F1} hours ago " +
                    $"(> {UnhealthyThresholdHours}h threshold). Job may be failing.",
                    data: data);
            }

            if (ageHours >= DegradedThresholdHours)
            {
                return HealthCheckResult.Degraded(
                    $"Last reconciliation was {ageHours:F1} hours ago " +
                    $"(> {DegradedThresholdHours}h threshold). Check job schedule.",
                    data: data);
            }

            return HealthCheckResult.Healthy(
                $"Reconciliation is current (last completed {ageHours:F1} hours ago).",
                data: data);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to check reconciliation job health");
            return HealthCheckResult.Unhealthy(
                "Failed to check reconciliation job health.", ex);
        }
    }
}
