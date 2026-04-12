using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Infrastructure.Options;

namespace VelocityCredit.Infrastructure.Jobs;

public class StalePaymentCleanupJob : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<StalePaymentCleanupJob> _logger;
    private readonly StalePaymentCleanupOptions _options;

    public StalePaymentCleanupJob(
        IServiceScopeFactory scopeFactory,
        ILogger<StalePaymentCleanupJob> logger,
        IOptions<BackgroundJobOptions> options)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _options = options.Value.StalePaymentCleanup;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogInformation("Stale payment cleanup job is disabled");
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(_options.IntervalMinutes));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await ProcessAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Stale payment cleanup job failed");
            }
        }
    }

    private async Task ProcessAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var threshold = TimeSpan.FromMinutes(_options.StaleThresholdMinutes);
        var stalePayments = await unitOfWork.Payments.GetStalePaymentsAsync(threshold, ct);

        int count = 0;
        foreach (var payment in stalePayments)
        {
            payment.MarkAsFailed("Order expired — user abandoned checkout");
            count++;
        }

        if (count > 0)
        {
            await unitOfWork.SaveChangesAsync(ct);
            _logger.LogInformation("Cleaned up {Count} stale payments", count);
        }
    }
}
