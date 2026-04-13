using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Infrastructure.HealthChecks;

/// <summary>
/// Health check that monitors for stale payments stuck in Initiated status.
/// Payments should transition from Initiated within minutes.
/// Stale payments indicate checkout abandonment or processing issues.
/// </summary>
public sealed class StalePaymentHealthCheck : IHealthCheck
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ITimeProvider _timeProvider;
    private readonly ILogger<StalePaymentHealthCheck> _logger;

    /// <summary>
    /// Age threshold (in minutes) after which an Initiated payment is considered stale.
    /// </summary>
    public const int StaleThresholdMinutes = 30;

    /// <summary>
    /// Number of stale payments before the check reports degraded health.
    /// </summary>
    public const int DegradedThreshold = 10;

    /// <summary>
    /// Number of stale payments before the check reports unhealthy.
    /// </summary>
    public const int UnhealthyThreshold = 20;

    public StalePaymentHealthCheck(
        IUnitOfWork unitOfWork,
        ITimeProvider timeProvider,
        ILogger<StalePaymentHealthCheck> logger)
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
            var cutoff = _timeProvider.UtcNow.AddMinutes(-StaleThresholdMinutes);

            var staleCount = await _unitOfWork.Payments
                .CountByStatusBeforeAsync(PaymentStatus.Initiated, cutoff, cancellationToken);

            var data = new Dictionary<string, object>
            {
                ["StalePayments"] = staleCount,
                ["StaleThresholdMinutes"] = StaleThresholdMinutes,
                ["DegradedThreshold"] = DegradedThreshold,
                ["UnhealthyThreshold"] = UnhealthyThreshold
            };

            if (staleCount >= UnhealthyThreshold)
            {
                _logger.LogWarning(
                    "High number of stale payments detected: {StaleCount}", staleCount);
                return HealthCheckResult.Unhealthy(
                    $"{staleCount} payments stuck in Initiated status for > {StaleThresholdMinutes} min.",
                    data: data);
            }

            if (staleCount >= DegradedThreshold)
            {
                return HealthCheckResult.Degraded(
                    $"{staleCount} payments stuck in Initiated status for > {StaleThresholdMinutes} min.",
                    data: data);
            }

            return HealthCheckResult.Healthy(
                $"No significant stale payments ({staleCount} found).",
                data: data);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to check for stale payments");
            return HealthCheckResult.Unhealthy(
                "Failed to check for stale payments.", ex);
        }
    }
}
