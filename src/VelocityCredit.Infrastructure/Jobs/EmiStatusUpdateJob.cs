using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Infrastructure.Options;

namespace VelocityCredit.Infrastructure.Jobs;

public class EmiStatusUpdateJob : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<EmiStatusUpdateJob> _logger;
    private readonly EmiStatusUpdateOptions _options;

    public EmiStatusUpdateJob(
        IServiceScopeFactory scopeFactory,
        ILogger<EmiStatusUpdateJob> logger,
        IOptions<BackgroundJobOptions> options)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _options = options.Value.EmiStatusUpdate;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogInformation("EMI status update job is disabled");
            return;
        }

        // Wait until the configured time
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
                _logger.LogError(ex, "EMI status update job failed");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task ProcessAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var time = scope.ServiceProvider.GetRequiredService<ITimeProvider>();

        var today = DateOnly.FromDateTime(time.UtcNow);
        _logger.LogInformation("Starting EMI status update for date {Date}", today);

        // This is a placeholder for bulk EMI status updates.
        // Real implementation would use ExecuteUpdateAsync for bulk operations.
        await unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation("EMI status update completed for date {Date}", today);
    }

    private async Task WaitUntilRunTimeAsync(CancellationToken ct)
    {
        if (!TimeOnly.TryParse(_options.RunAtUtc, out var runTime)) return;
        var now = DateTime.UtcNow;
        var nextRun = new DateTime(now.Year, now.Month, now.Day, runTime.Hour, runTime.Minute, 0, DateTimeKind.Utc);
        if (nextRun <= now) nextRun = nextRun.AddDays(1);
        var delay = nextRun - now;
        if (delay > TimeSpan.Zero)
            await Task.Delay(delay, ct);
    }
}
