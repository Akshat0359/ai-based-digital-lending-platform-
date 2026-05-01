using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Infrastructure.Options;
using VelocityCredit.Infrastructure.Services.Razorpay;

namespace VelocityCredit.Infrastructure.Jobs;

/// <summary>
/// Daily merchant-balance polling job (Phase 02 §16.1, §18.4). Calls
/// <see cref="IRazorpayService.GetMerchantBalanceAsync"/> and updates the
/// <c>merchant.balance_rupees</c> OpenTelemetry gauge so dashboards stay
/// fresh even on days with no webhook activity. Does not write a ledger row;
/// real balance changes flow in via top-up / disbursement handlers.
/// </summary>
public sealed class BalanceSnapshotJob : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly RazorpayMetrics _metrics;
    private readonly ILogger<BalanceSnapshotJob> _logger;
    private readonly BalanceSnapshotOptions _options;

    public BalanceSnapshotJob(
        IServiceScopeFactory scopeFactory,
        RazorpayMetrics metrics,
        ILogger<BalanceSnapshotJob> logger,
        IOptions<BackgroundJobOptions> options)
    {
        _scopeFactory = scopeFactory;
        _metrics = metrics;
        _logger = logger;
        _options = options.Value.BalanceSnapshot;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogInformation("Balance snapshot job is disabled");
            return;
        }

        await WaitUntilRunTimeAsync(stoppingToken);

        using var timer = new PeriodicTimer(TimeSpan.FromHours(24));
        do
        {
            try
            {
                await ProcessAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Balance snapshot job failed");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task ProcessAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var razorpay = scope.ServiceProvider.GetRequiredService<IRazorpayService>();

        var snapshot = await razorpay.GetMerchantBalanceAsync(ct);
        _metrics.SetMerchantBalance(snapshot.BalanceInRupees);
        _logger.LogInformation(
            "Balance snapshot: {Balance} {Currency} at {FetchedAt:o}",
            snapshot.BalanceInRupees, snapshot.Currency, snapshot.FetchedAt);
    }

    private async Task WaitUntilRunTimeAsync(CancellationToken ct)
    {
        if (!TimeOnly.TryParse(_options.RunAtUtc, out var runTime)) return;
        var now = DateTime.UtcNow;
        var nextRun = new DateTime(now.Year, now.Month, now.Day, runTime.Hour, runTime.Minute, 0, DateTimeKind.Utc);
        if (nextRun <= now) nextRun = nextRun.AddDays(1);
        var delay = nextRun - now;
        _logger.LogInformation("Balance snapshot next run at {NextRun:o}", nextRun);
        try { await Task.Delay(delay, ct); }
        catch (OperationCanceledException) { /* shutting down */ }
    }
}
