using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Abstractions;

/// <summary>
/// Computes dashboard metrics and chart data via EF Core LINQ aggregation queries.
/// All reads use AsNoTracking for performance.
/// </summary>
public interface IDashboardAggregationService
{
    /// <summary>Computes all dashboard KPI metrics for the given date.</summary>
    Task<DashboardMetrics> ComputeAllMetricsAsync(
        DateOnly asOfDate, CancellationToken ct = default);

    /// <summary>Gets application funnel chart data.</summary>
    Task<IReadOnlyList<ChartDataPoint>> GetApplicationFunnelAsync(
        ChartPeriod period, DateRange range, CancellationToken ct = default);

    /// <summary>Gets monthly disbursement chart data.</summary>
    Task<IReadOnlyList<ChartDataPoint>> GetMonthlyDisbursementAsync(
        ChartPeriod period, DateRange range, CancellationToken ct = default);

    /// <summary>Gets portfolio quality breakdown chart data.</summary>
    Task<IReadOnlyList<ChartDataPoint>> GetPortfolioQualityAsync(
        CancellationToken ct = default);

    /// <summary>Gets collection efficiency trend chart data.</summary>
    Task<IReadOnlyList<ChartDataPoint>> GetCollectionEfficiencyAsync(
        ChartPeriod period, DateRange range, CancellationToken ct = default);

    /// <summary>Gets revenue breakdown chart data.</summary>
    Task<IReadOnlyList<ChartDataPoint>> GetRevenueBreakdownAsync(
        ChartPeriod period, DateRange range, CancellationToken ct = default);

    /// <summary>Gets NPA trend chart data.</summary>
    Task<IReadOnlyList<ChartDataPoint>> GetNpaTrendAsync(
        ChartPeriod period, DateRange range, CancellationToken ct = default);
}

/// <summary>A single data point for dashboard charts.</summary>
public sealed record ChartDataPoint(
    string Label,
    decimal Value,
    decimal? SecondaryValue = null,
    string? Category = null);

/// <summary>A date range value object for chart queries.</summary>
public sealed record DateRange(DateOnly Start, DateOnly End)
{
    public int TotalDays => End.DayNumber - Start.DayNumber;
}
