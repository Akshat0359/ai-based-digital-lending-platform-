using VelocityCredit.AdminApi.Authorization;
using VelocityCredit.Application.Admin.Commands.Dashboard;
using VelocityCredit.Application.Admin.Queries.Dashboard;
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
    public async Task<IActionResult> GetStats(CancellationToken cancellationToken)
    {
        LogGettingStats();

        var stats = await _mediator.Send(new GetDashboardStatsQuery(), cancellationToken);

        return Ok(ApiResponse<DashboardStatsDto>.Ok(
            stats, "Dashboard statistics retrieved successfully"));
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
    public async Task<IActionResult> GetChart(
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
                return UnprocessableEntity(
                    ApiResponse<object>.Fail("'from' date must be on or before 'to' date."));
            }

            var daySpan = to.Value.DayNumber - from.Value.DayNumber;
            if (daySpan > 730)
            {
                return UnprocessableEntity(
                    ApiResponse<object>.Fail("Date range must not exceed 2 years (730 days)."));
            }
        }

        var chart = await _mediator.Send(
            new GetDashboardChartQuery(metric, period, from, to), cancellationToken);

        return Ok(ApiResponse<ChartDataDto>.Ok(chart, "Chart data retrieved successfully"));
    }

    // ── Commands ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Triggers an asynchronous refresh of the dashboard statistics cache.
    /// </summary>
    /// <response code="202">Refresh request accepted.</response>
    [HttpPost("refresh")]
    [Authorize(Policy = AdminPolicyNames.Dashboard.Refresh)]
    [ProducesResponseType(typeof(ApiResponse<DashboardRefreshResultDto>), StatusCodes.Status202Accepted)]
    public async Task<IActionResult> Refresh(CancellationToken cancellationToken)
    {
        LogRefreshRequested();

        var result = await _mediator.Send(new RefreshDashboardCommand(), cancellationToken);
        if (result.IsFailure)
        {
            return UnprocessableEntity(ApiResponse<object>.Fail(result.Error ?? "Refresh failed"));
        }

        return AcceptedAtAction(
            nameof(GetStats),
            ApiResponse<DashboardRefreshResultDto>.Ok(result.Value!, "Dashboard refresh initiated"));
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
