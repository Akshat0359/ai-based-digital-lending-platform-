using VelocityCredit.AdminApi.Authorization;
using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Domain.Enums;
using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace VelocityCredit.AdminApi.Controllers;

/// <summary>
/// Admin endpoints for the operational dashboard.
/// Provides KPI statistics, chart data, and cache refresh operations.
/// </summary>
[ApiController]
[Route("api/v{version:apiVersion}/admin/dashboard")]
[ApiVersion("1.0")]
[Authorize]
[Produces("application/json")]
public partial class AdminDashboardController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ILogger<AdminDashboardController> _logger;

    public AdminDashboardController(IMediator mediator, ILogger<AdminDashboardController> logger)
    {
        _mediator = mediator;
        _logger = logger;
    }

    // ── Queries ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Returns dashboard KPI statistics including user counts, loan pipeline,
    /// disbursement totals, collection efficiency, and revenue.
    /// </summary>
    /// <response code="200">Dashboard statistics snapshot.</response>
    [HttpGet("stats")]
    [Authorize(Policy = AdminPolicyNames.Dashboard.View)]
    [ProducesResponseType(typeof(ApiResponse<DashboardStatsDto>), StatusCodes.Status200OK)]
    public Task<IActionResult> GetStats(CancellationToken cancellationToken)
    {
        LogGettingStats();

        // TODO: dispatch GetDashboardStatsQuery via MediatR when handler is implemented
        // var result = await _mediator.Send(new GetDashboardStatsQuery(), cancellationToken);

        var stub = new DashboardStatsDto
        {
            TotalRegisteredUsers = 0,
            TotalKycVerifiedUsers = 0,
            ApplicationsPipeline = new ApplicationPipelineDto(),
            ActiveLoansCount = 0,
            TotalDisbursedAmount = 0m,
            MonthlyDisbursedAmount = 0m,
            EmiExpectedThisMonth = 0m,
            EmiCollectedThisMonth = 0m,
            EmiOverdueAmount = 0m,
            DefaultRate = 0m,
            CollectionEfficiency = 0m,
            RevenueThisMonth = 0m,
            RevenueThisQuarter = 0m,
            RevenueThisYear = 0m,
            PortfolioBreakdown = new PortfolioBreakdownDto
            {
                Active = new PortfolioSegmentDto(),
                Overdue = new PortfolioSegmentDto(),
                Npa = new PortfolioSegmentDto(),
                Closed = new PortfolioSegmentDto(),
            },
            HighRiskApplicationsCount = 0,
            AiPredictionsToday = 0,
            SnapshotGeneratedAt = DateTime.UtcNow,
            IsCachedData = false,
        };

        IActionResult result = Ok(ApiResponse<DashboardStatsDto>.Ok(
            stub, "Dashboard statistics retrieved successfully"));
        return Task.FromResult(result);
    }

    /// <summary>
    /// Returns chart data for a specific dashboard metric and time range.
    /// </summary>
    /// <param name="metric">The chart metric to retrieve.</param>
    /// <param name="period">Time granularity (default: Monthly).</param>
    /// <param name="from">Optional start date for the chart range.</param>
    /// <param name="to">Optional end date for the chart range.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <response code="200">Chart data for the requested metric.</response>
    /// <response code="422">Invalid date range.</response>
    [HttpGet("charts/{metric}")]
    [Authorize(Policy = AdminPolicyNames.Dashboard.View)]
    [ProducesResponseType(typeof(ApiResponse<ChartDataDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status422UnprocessableEntity)]
    public Task<IActionResult> GetChart(
        [FromRoute] DashboardChartMetric metric,
        [FromQuery] ChartPeriod period = ChartPeriod.Monthly,
        [FromQuery] DateOnly? from = null,
        [FromQuery] DateOnly? to = null,
        CancellationToken cancellationToken = default)
    {
        LogGettingChart(metric, period);

        if (from.HasValue && to.HasValue)
        {
            if (from.Value > to.Value)
            {
                IActionResult bad = UnprocessableEntity(
                    ApiResponse<object>.Fail("'from' date must be on or before 'to' date."));
                return Task.FromResult(bad);
            }

            var daySpan = to.Value.DayNumber - from.Value.DayNumber;
            if (daySpan > 730)
            {
                IActionResult bad = UnprocessableEntity(
                    ApiResponse<object>.Fail("Date range must not exceed 2 years (730 days)."));
                return Task.FromResult(bad);
            }
        }

        // TODO: dispatch GetDashboardChartQuery via MediatR when handler is implemented
        // var result = await _mediator.Send(
        //     new GetDashboardChartQuery(metric, period, from, to), cancellationToken);

        var stub = new ChartDataDto
        {
            ChartType = "line",
            Title = $"{metric} chart",
            Labels = [],
            Datasets = [],
        };

        IActionResult ok = Ok(ApiResponse<ChartDataDto>.Ok(
            stub, "Chart data retrieved successfully"));
        return Task.FromResult(ok);
    }

    // ── Commands ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Triggers an asynchronous refresh of the dashboard statistics cache.
    /// </summary>
    /// <response code="202">Refresh request accepted.</response>
    [HttpPost("refresh")]
    [Authorize(Policy = AdminPolicyNames.Dashboard.Refresh)]
    [ProducesResponseType(typeof(ApiResponse<DashboardRefreshResultDto>), StatusCodes.Status202Accepted)]
    public Task<IActionResult> Refresh(CancellationToken cancellationToken)
    {
        LogRefreshRequested();

        // TODO: dispatch RefreshDashboardCommand via MediatR when handler is implemented
        // var result = await _mediator.Send(new RefreshDashboardCommand(), cancellationToken);

        var stub = new DashboardRefreshResultDto
        {
            Accepted = true,
            PreviousRefreshAt = null,
            EstimatedCompletionAt = DateTime.UtcNow.AddSeconds(30),
        };

        IActionResult accepted = AcceptedAtAction(
            nameof(GetStats),
            ApiResponse<DashboardRefreshResultDto>.Ok(stub, "Dashboard refresh initiated"));
        return Task.FromResult(accepted);
    }

    #region Logging

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Admin retrieving dashboard statistics")]
    private partial void LogGettingStats();

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Admin retrieving chart data — metric {Metric}, period {Period}")]
    private partial void LogGettingChart(DashboardChartMetric metric, ChartPeriod period);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Admin requested dashboard refresh")]
    private partial void LogRefreshRequested();

    #endregion
}
