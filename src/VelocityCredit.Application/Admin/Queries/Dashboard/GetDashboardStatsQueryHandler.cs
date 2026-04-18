using System.Text.Json;
using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Contracts.Admin;
using VelocityCredit.Domain.Entities.Admin;

namespace VelocityCredit.Application.Admin.Queries.Dashboard;

/// <summary>
/// Produces the <see cref="DashboardStatsDto"/> by invoking
/// <see cref="IDashboardAggregationService"/>. Results are briefly cached in
/// memory so the dashboard page can refresh cheaply; <see cref="Commands.Dashboard.RefreshDashboardCommand"/>
/// invalidates the cache.
/// </summary>
public sealed class GetDashboardStatsQueryHandler
    : IRequestHandler<GetDashboardStatsQuery, DashboardStatsDto>
{
    internal const string CacheKey = "admin:dashboard:stats";
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(2);

    private readonly IDashboardAggregationService _aggregation;
    private readonly IDashboardCache _cache;
    private readonly ITimeProvider _timeProvider;
    private readonly ILogger<GetDashboardStatsQueryHandler> _logger;

    public GetDashboardStatsQueryHandler(
        IDashboardAggregationService aggregation,
        IDashboardCache cache,
        ITimeProvider timeProvider,
        ILogger<GetDashboardStatsQueryHandler> logger)
    {
        _aggregation = aggregation;
        _cache = cache;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<DashboardStatsDto> Handle(
        GetDashboardStatsQuery request, CancellationToken cancellationToken)
    {
        if (_cache.TryGet<DashboardStatsDto>(CacheKey, out var cached) && cached is not null)
        {
            _logger.LogDebug("Returning cached dashboard stats");
            return cached with { IsCachedData = true };
        }

        var asOfUtc = _timeProvider.UtcNow;
        var asOfDate = DateOnly.FromDateTime(asOfUtc);

        var metrics = await _aggregation.ComputeAllMetricsAsync(asOfDate, cancellationToken);
        var dto = Map(metrics, asOfUtc);

        _cache.Set(CacheKey, dto, CacheDuration);
        return dto;
    }

    internal static DashboardStatsDto Map(DashboardMetrics metrics, DateTime generatedAt)
    {
        var pipeline = ParseApplicationPipeline(metrics.ApplicationsPipeline);
        var breakdown = ParsePortfolioBreakdown(metrics.PortfolioBreakdown);

        var collectionEfficiency = metrics.EmiExpectedThisMonth > 0
            ? decimal.Round(
                metrics.EmiCollectedThisMonth / metrics.EmiExpectedThisMonth * 100m,
                2,
                MidpointRounding.AwayFromZero)
            : 0m;

        return new DashboardStatsDto
        {
            TotalRegisteredUsers = metrics.TotalRegisteredUsers,
            TotalKycVerifiedUsers = metrics.TotalKycVerifiedUsers,
            ApplicationsPipeline = pipeline,
            ActiveLoansCount = metrics.ActiveLoansCount,
            TotalDisbursedAmount = metrics.TotalDisbursedAmount,
            MonthlyDisbursedAmount = metrics.MonthlyDisbursedAmount,
            EmiExpectedThisMonth = metrics.EmiExpectedThisMonth,
            EmiCollectedThisMonth = metrics.EmiCollectedThisMonth,
            EmiOverdueAmount = metrics.EmiOverdueAmount,
            DefaultRate = metrics.DefaultRate,
            CollectionEfficiency = collectionEfficiency,
            RevenueThisMonth = metrics.RevenueThisMonth,
            RevenueThisQuarter = metrics.RevenueThisQuarter,
            RevenueThisYear = metrics.RevenueThisYear,
            PortfolioBreakdown = breakdown,
            HighRiskApplicationsCount = metrics.HighRiskApplicationsCount,
            AiPredictionsToday = metrics.AiPredictionsToday,
            SnapshotGeneratedAt = generatedAt,
            IsCachedData = false,
        };
    }

    private static ApplicationPipelineDto ParseApplicationPipeline(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new ApplicationPipelineDto();
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            return new ApplicationPipelineDto
            {
                Submitted = GetInt(root, "submitted"),
                UnderReview = GetInt(root, "underReview"),
                Approved = GetInt(root, "approved"),
                Rejected = GetInt(root, "rejected"),
                Disbursed = GetInt(root, "disbursed"),
            };
        }
        catch (JsonException)
        {
            return new ApplicationPipelineDto();
        }
    }

    private static PortfolioBreakdownDto ParsePortfolioBreakdown(string? json)
    {
        var empty = new PortfolioBreakdownDto
        {
            Active = new PortfolioSegmentDto(),
            Overdue = new PortfolioSegmentDto(),
            Npa = new PortfolioSegmentDto(),
            Closed = new PortfolioSegmentDto(),
        };

        if (string.IsNullOrWhiteSpace(json))
        {
            return empty;
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            return new PortfolioBreakdownDto
            {
                Active = ReadSegment(root, "active"),
                Overdue = ReadSegment(root, "overdue"),
                Npa = ReadSegment(root, "defaultednpa", "npa"),
                Closed = ReadSegment(root, "closed", "fullyrepaid"),
            };
        }
        catch (JsonException)
        {
            return empty;
        }
    }

    private static PortfolioSegmentDto ReadSegment(JsonElement root, params string[] keys)
    {
        foreach (var key in keys)
        {
            if (root.TryGetProperty(key, out var node) && node.ValueKind == JsonValueKind.Object)
            {
                return new PortfolioSegmentDto
                {
                    Count = GetInt(node, "count"),
                    Amount = GetDecimal(node, "amount"),
                };
            }
        }

        return new PortfolioSegmentDto();
    }

    private static int GetInt(JsonElement element, string name) =>
        element.TryGetProperty(name, out var node) && node.TryGetInt32(out var value) ? value : 0;

    private static decimal GetDecimal(JsonElement element, string name) =>
        element.TryGetProperty(name, out var node) && node.TryGetDecimal(out var value) ? value : 0m;
}
