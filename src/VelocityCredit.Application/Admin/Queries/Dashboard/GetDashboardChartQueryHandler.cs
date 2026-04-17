using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Contracts.Admin;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Admin.Queries.Dashboard;

/// <summary>
/// Builds a <see cref="ChartDataDto"/> by delegating to the matching method on
/// <see cref="IDashboardAggregationService"/>. A sensible default date range is
/// applied when the caller omits <c>from</c>/<c>to</c>.
/// </summary>
public sealed class GetDashboardChartQueryHandler
    : IRequestHandler<GetDashboardChartQuery, ChartDataDto>
{
    private readonly IDashboardAggregationService _aggregation;
    private readonly ITimeProvider _timeProvider;
    private readonly ILogger<GetDashboardChartQueryHandler> _logger;

    public GetDashboardChartQueryHandler(
        IDashboardAggregationService aggregation,
        ITimeProvider timeProvider,
        ILogger<GetDashboardChartQueryHandler> logger)
    {
        _aggregation = aggregation;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<ChartDataDto> Handle(
        GetDashboardChartQuery request, CancellationToken cancellationToken)
    {
        var range = ResolveRange(request.From, request.To);
        _logger.LogDebug(
            "Building chart {Metric} for {Start}..{End}", request.Metric, range.Start, range.End);

        return request.Metric switch
        {
            DashboardChartMetric.ApplicationFunnel => BuildPieLike(
                await _aggregation.GetApplicationFunnelAsync(request.Period, range, cancellationToken),
                "bar", "Application funnel", "Applications"),

            DashboardChartMetric.MonthlyDisbursement => BuildLine(
                await _aggregation.GetMonthlyDisbursementAsync(request.Period, range, cancellationToken),
                "Monthly disbursement",
                "Amount"),

            DashboardChartMetric.PortfolioQuality => BuildPieLike(
                await _aggregation.GetPortfolioQualityAsync(cancellationToken),
                "pie", "Portfolio quality", "Outstanding"),

            DashboardChartMetric.CollectionEfficiency => BuildLine(
                await _aggregation.GetCollectionEfficiencyAsync(request.Period, range, cancellationToken),
                "Collection efficiency",
                "Efficiency %"),

            DashboardChartMetric.RevenueBreakdown => BuildLine(
                await _aggregation.GetRevenueBreakdownAsync(request.Period, range, cancellationToken),
                "Revenue breakdown",
                "Revenue"),

            DashboardChartMetric.NpaTrend => BuildLine(
                await _aggregation.GetNpaTrendAsync(request.Period, range, cancellationToken),
                "NPA trend",
                "NPA outstanding"),

            _ => new ChartDataDto
            {
                ChartType = "line",
                Title = request.Metric.ToString(),
                Labels = [],
                Datasets = [],
            },
        };
    }

    private DateRange ResolveRange(DateOnly? from, DateOnly? to)
    {
        var today = DateOnly.FromDateTime(_timeProvider.UtcNow);
        var end = to ?? today;
        var start = from ?? end.AddMonths(-6);
        return new DateRange(start, end);
    }

    private static ChartDataDto BuildLine(
        IReadOnlyList<ChartDataPoint> points, string title, string seriesLabel)
    {
        return new ChartDataDto
        {
            ChartType = "line",
            Title = title,
            Labels = points.Select(p => p.Label).ToArray(),
            Datasets =
            [
                new ChartDatasetDto
                {
                    Label = seriesLabel,
                    Data = points.Select(p => p.Value).ToArray(),
                },
            ],
        };
    }

    private static ChartDataDto BuildPieLike(
        IReadOnlyList<ChartDataPoint> points, string chartType, string title, string seriesLabel)
    {
        return new ChartDataDto
        {
            ChartType = chartType,
            Title = title,
            Labels = points.Select(p => p.Label).ToArray(),
            Datasets =
            [
                new ChartDatasetDto
                {
                    Label = seriesLabel,
                    Data = points.Select(p => p.Value).ToArray(),
                },
            ],
        };
    }
}
