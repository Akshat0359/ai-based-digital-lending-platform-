using MediatR;
using VelocityCredit.Contracts.Admin;

namespace VelocityCredit.Application.Admin.Queries.Dashboard;

/// <summary>
/// Retrieves the current admin dashboard KPI statistics.
/// Runs aggregation queries via <see cref="Abstractions.IDashboardAggregationService"/>.
/// </summary>
public sealed record GetDashboardStatsQuery() : IRequest<DashboardStatsDto>;
