using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace VelocityCredit.ApiClient.Services;

/// <summary>
/// API client for admin dashboard statistics, charts, and refresh operations.
/// </summary>
public sealed class AdminDashboardApiClient : ApiClientServiceBase, IAdminDashboardApiClient
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AdminDashboardApiClient"/> class.
    /// </summary>
    public AdminDashboardApiClient(HttpClient httpClient, ILogger<AdminDashboardApiClient> logger)
        : base(httpClient, logger)
    {
    }

    /// <inheritdoc/>
    protected override string BasePath => "api/v1/admin/dashboard";

    /// <inheritdoc/>
    public Task<ApiResponse<DashboardStatsDto>> GetStatsAsync(
        CancellationToken cancellationToken = default)
        => GetAsync<DashboardStatsDto>("stats", cancellationToken);

    /// <inheritdoc/>
    public Task<ApiResponse<ChartDataDto>> GetChartDataAsync(
        DashboardChartMetric metric,
        ChartPeriod period = ChartPeriod.Monthly,
        DateOnly? from = null,
        DateOnly? to = null,
        CancellationToken cancellationToken = default)
    {
        var endpoint = $"charts/{metric}?period={period}";

        if (from.HasValue)
            endpoint += $"&from={from.Value:yyyy-MM-dd}";

        if (to.HasValue)
            endpoint += $"&to={to.Value:yyyy-MM-dd}";

        return GetAsync<ChartDataDto>(endpoint, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<ApiResponse<DashboardRefreshResultDto>> RefreshAsync(
        CancellationToken cancellationToken = default)
        => PostAsync<object, DashboardRefreshResultDto>("refresh", new { }, cancellationToken);
}
