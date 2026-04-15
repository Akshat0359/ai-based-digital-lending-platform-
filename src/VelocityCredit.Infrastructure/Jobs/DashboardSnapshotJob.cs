using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Domain.Entities.Admin;

namespace VelocityCredit.Infrastructure.Jobs;

/// <summary>
/// Background job that computes dashboard metrics daily at 1:00 AM IST
/// and stores them as a DashboardSnapshot for fast dashboard loading.
/// Falls back gracefully — if this job fails, the dashboard query handler
/// performs live aggregation instead.
/// </summary>
public class DashboardSnapshotJob : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<DashboardSnapshotJob> _logger;

    public DashboardSnapshotJob(
        IServiceScopeFactory scopeFactory,
        ILogger<DashboardSnapshotJob> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var delay = JobSchedulingHelper.CalculateDelayUntilIst(1, 0);
        _logger.LogInformation(
            "DashboardSnapshotJob scheduled. First run in {Delay}", delay);

        await Task.Delay(delay, stoppingToken);

        using var timer = new PeriodicTimer(TimeSpan.FromHours(24));
        do
        {
            await RunSnapshotAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task RunSnapshotAsync(CancellationToken ct)
    {
        _logger.LogInformation("Starting daily dashboard snapshot computation");

        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var aggregationService = scope.ServiceProvider
                .GetRequiredService<IDashboardAggregationService>();
            var unitOfWork = scope.ServiceProvider
                .GetRequiredService<IUnitOfWork>();

            var today = JobSchedulingHelper.GetCurrentIstDate();
            var metrics = await aggregationService.ComputeAllMetricsAsync(today, ct);

            var existing = await unitOfWork.DashboardSnapshots.GetByDateAsync(today, ct);
            if (existing != null)
            {
                existing.UpdateMetrics(metrics);
            }
            else
            {
                var snapshot = DashboardSnapshot.Create(today);
                snapshot.UpdateMetrics(metrics);
                await unitOfWork.DashboardSnapshots.UpsertAsync(snapshot, ct);
            }

            await unitOfWork.SaveChangesAsync(ct);

            _logger.LogInformation(
                "Dashboard snapshot completed for {Date}. ActiveLoans={ActiveLoans}",
                today, metrics.ActiveLoansCount);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Dashboard snapshot job failed");
        }
    }
}
