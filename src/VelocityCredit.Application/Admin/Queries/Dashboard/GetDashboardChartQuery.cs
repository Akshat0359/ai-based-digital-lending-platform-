using MediatR;
using VelocityCredit.Contracts.Admin;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Admin.Queries.Dashboard;

/// <summary>
/// Retrieves time-bucketed chart data for a single dashboard metric.
/// </summary>
public sealed record GetDashboardChartQuery(
    DashboardChartMetric Metric,
    ChartPeriod Period,
    DateOnly? From,
    DateOnly? To) : IRequest<ChartDataDto>;
