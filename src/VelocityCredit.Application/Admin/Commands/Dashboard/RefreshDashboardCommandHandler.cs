using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Admin.Queries.Dashboard;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Admin;

namespace VelocityCredit.Application.Admin.Commands.Dashboard;

/// <summary>
/// Handles <see cref="RefreshDashboardCommand"/>. Currently invalidates the
/// in-memory cache used by <see cref="GetDashboardStatsQueryHandler"/>; the
/// actual materialised-view refresh (when introduced) can be scheduled here.
/// </summary>
public sealed class RefreshDashboardCommandHandler
    : IRequestHandler<RefreshDashboardCommand, Result<DashboardRefreshResultDto>>
{
    private readonly IDashboardCache _cache;
    private readonly ITimeProvider _timeProvider;
    private readonly ILogger<RefreshDashboardCommandHandler> _logger;

    public RefreshDashboardCommandHandler(
        IDashboardCache cache,
        ITimeProvider timeProvider,
        ILogger<RefreshDashboardCommandHandler> logger)
    {
        _cache = cache;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public Task<Result<DashboardRefreshResultDto>> Handle(
        RefreshDashboardCommand request, CancellationToken cancellationToken)
    {
        DateTime? previous = null;
        if (_cache.TryGet<DashboardStatsDto>(
                GetDashboardStatsQueryHandler.CacheKey, out var cached) && cached is not null)
        {
            previous = cached.SnapshotGeneratedAt;
        }

        _cache.Remove(GetDashboardStatsQueryHandler.CacheKey);
        _logger.LogInformation("Dashboard stats cache invalidated by refresh command");

        var now = _timeProvider.UtcNow;
        var dto = new DashboardRefreshResultDto
        {
            Accepted = true,
            PreviousRefreshAt = previous,
            EstimatedCompletionAt = now.AddSeconds(5),
        };

        return Task.FromResult(Result<DashboardRefreshResultDto>.Success(dto));
    }
}
