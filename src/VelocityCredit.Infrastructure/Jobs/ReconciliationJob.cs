using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;

namespace VelocityCredit.Infrastructure.Jobs;

/// <summary>
/// Background job that runs daily reconciliation at 2:00 AM IST.
/// Fetches yesterday's Razorpay settlements, matches them against DB payments,
/// and stores the reconciliation report for admin review.
/// </summary>
public class ReconciliationJob : BackgroundService
{
    /// <summary>System user ID used for automated reconciliation runs.</summary>
    private static readonly Guid SystemUserId =
        Guid.Parse("00000000-0000-0000-0000-000000000001");

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ReconciliationJob> _logger;

    public ReconciliationJob(
        IServiceScopeFactory scopeFactory,
        ILogger<ReconciliationJob> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var delay = JobSchedulingHelper.CalculateDelayUntilIst(2, 0);
        _logger.LogInformation(
            "ReconciliationJob scheduled. First run in {Delay}", delay);

        await Task.Delay(delay, stoppingToken);

        using var timer = new PeriodicTimer(TimeSpan.FromHours(24));
        do
        {
            await RunReconciliationAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task RunReconciliationAsync(CancellationToken ct)
    {
        var yesterday = JobSchedulingHelper.GetCurrentIstDate().AddDays(-1);
        _logger.LogInformation("Starting daily reconciliation for {Date}", yesterday);

        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var engine = scope.ServiceProvider
                .GetRequiredService<IReconciliationEngine>();

            var result = await engine.RunAsync(yesterday, yesterday, SystemUserId, ct);

            _logger.LogInformation(
                "Reconciliation completed for {Date}. Matched={Matched}, " +
                "Unmatched={Unmatched}, Missing={Missing}, Mismatch={Mismatch}",
                yesterday, result.MatchedCount, result.UnmatchedInRazorpayCount,
                result.MissingInRazorpayCount, result.AmountMismatchCount);

            if (result.UnmatchedInRazorpayCount > 0
                || result.MissingInRazorpayCount > 0
                || result.AmountMismatchCount > 0)
            {
                _logger.LogWarning(
                    "Reconciliation found discrepancies for {Date}. Review required.",
                    yesterday);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Daily reconciliation job failed for {Date}", yesterday);
        }
    }
}
