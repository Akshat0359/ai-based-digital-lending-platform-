using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Infrastructure.Options;

namespace VelocityCredit.Infrastructure.Jobs;

public class EmiReminderJob : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<EmiReminderJob> _logger;
    private readonly EmiReminderOptions _options;

    public EmiReminderJob(
        IServiceScopeFactory scopeFactory,
        ILogger<EmiReminderJob> logger,
        IOptions<BackgroundJobOptions> options)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _options = options.Value.EmiReminder;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogInformation("EMI reminder job is disabled");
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
                _logger.LogError(ex, "EMI reminder job failed");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task ProcessAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        _logger.LogInformation("EMI reminder job processing with {Days} days before due", _options.ReminderDaysBefore);

        // Placeholder: query EMIs due in _options.ReminderDaysBefore days,
        // queue reminder notifications via unitOfWork.Notifications
        await unitOfWork.SaveChangesAsync(ct);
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
