using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;

namespace VelocityCredit.Infrastructure.HealthChecks;

/// <summary>
/// Health check that monitors admin audit log table growth.
/// Reports degraded health if the table exceeds 500K rows (without archival configured),
/// indicating potential performance degradation on query operations.
/// Row count is cached for <see cref="CacheDurationSeconds"/> seconds to avoid
/// running an expensive COUNT(*) on every health probe.
/// </summary>
public sealed class AuditLogTableGrowthCheck : IHealthCheck
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ITimeProvider _timeProvider;
    private readonly ILogger<AuditLogTableGrowthCheck> _logger;

    /// <summary>
    /// Row count threshold before reporting degraded health.
    /// </summary>
    public const long DegradedThreshold = 500_000;

    /// <summary>
    /// Row count threshold before reporting unhealthy.
    /// </summary>
    public const long UnhealthyThreshold = 1_000_000;

    /// <summary>
    /// Duration in seconds to cache the row count between health probes.
    /// </summary>
    public const int CacheDurationSeconds = 300;

    private long _cachedRowCount;
    private DateTime _cacheExpiry = DateTime.MinValue;
    private readonly SemaphoreSlim _cacheLock = new(1, 1);

    public AuditLogTableGrowthCheck(
        IUnitOfWork unitOfWork,
        ITimeProvider timeProvider,
        ILogger<AuditLogTableGrowthCheck> logger)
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
            var now = _timeProvider.UtcNow;
            if (now >= _cacheExpiry)
            {
                await _cacheLock.WaitAsync(cancellationToken);
                try
                {
                    // Double-check after acquiring lock
                    if (_timeProvider.UtcNow >= _cacheExpiry)
                    {
                        _cachedRowCount = await _unitOfWork.AdminAuditLogs
                            .GetCountAsync(cancellationToken);
                        _cacheExpiry = _timeProvider.UtcNow.AddSeconds(CacheDurationSeconds);
                    }
                }
                finally
                {
                    _cacheLock.Release();
                }
            }

            var rowCount = Interlocked.Read(ref _cachedRowCount);

            var data = new Dictionary<string, object>
            {
                ["RowCount"] = rowCount,
                ["DegradedThreshold"] = DegradedThreshold,
                ["UnhealthyThreshold"] = UnhealthyThreshold
            };

            if (rowCount >= UnhealthyThreshold)
            {
                _logger.LogWarning(
                    "Admin audit log table has {RowCount} rows, exceeding unhealthy threshold",
                    rowCount);
                return HealthCheckResult.Unhealthy(
                    $"Admin audit log has {rowCount:N0} rows (> {UnhealthyThreshold:N0}). " +
                    "Consider archival or table partitioning.",
                    data: data);
            }

            if (rowCount >= DegradedThreshold)
            {
                return HealthCheckResult.Degraded(
                    $"Admin audit log has {rowCount:N0} rows (> {DegradedThreshold:N0}). " +
                    "Plan archival to maintain query performance.",
                    data: data);
            }

            return HealthCheckResult.Healthy(
                $"Admin audit log size is manageable ({rowCount:N0} rows).",
                data: data);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to check audit log table growth");
            return HealthCheckResult.Unhealthy(
                "Failed to check audit log table growth.", ex);
        }
    }
}
