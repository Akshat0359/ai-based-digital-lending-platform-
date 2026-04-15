using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.ApiClient.Services;

/// <summary>
/// API client interface for admin dashboard statistics, charts, and refresh operations.
/// </summary>
public interface IAdminDashboardApiClient
{
    /// <summary>
    /// Gets the current dashboard KPI statistics snapshot.
    /// </summary>
    Task<ApiResponse<DashboardStatsDto>> GetStatsAsync(
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets chart data for a specific dashboard metric with optional date filtering.
    /// </summary>
    /// <param name="metric">The chart metric to retrieve.</param>
    /// <param name="period">Time granularity for data aggregation.</param>
    /// <param name="from">Optional start date filter.</param>
    /// <param name="to">Optional end date filter.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<ApiResponse<ChartDataDto>> GetChartDataAsync(
        DashboardChartMetric metric,
        ChartPeriod period = ChartPeriod.Monthly,
        DateOnly? from = null,
        DateOnly? to = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Triggers an asynchronous refresh of the cached dashboard statistics.
    /// </summary>
    Task<ApiResponse<DashboardRefreshResultDto>> RefreshAsync(
        CancellationToken cancellationToken = default);
}
