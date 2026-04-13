using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Infrastructure.Options;

namespace VelocityCredit.Infrastructure.Jobs;

public class NotificationProcessorJob : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<NotificationProcessorJob> _logger;
    private readonly NotificationProcessorOptions _options;

    public NotificationProcessorJob(
        IServiceScopeFactory scopeFactory,
        ILogger<NotificationProcessorJob> logger,
        IOptions<BackgroundJobOptions> options)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _options = options.Value.NotificationProcessor;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogInformation("Notification processor job is disabled");
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(_options.IntervalSeconds));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await ProcessAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Notification processor job failed");
            }
        }
    }

    private async Task ProcessAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var sender = scope.ServiceProvider.GetRequiredService<INotificationSender>();

        // Claim the batch atomically — mark as Sending and persist before dispatching
        // to prevent other instances from picking up the same notifications.
        var notifications = (await unitOfWork.Notifications.GetQueuedAsync(
            _options.BatchSize, DateTime.UtcNow, ct)).ToList();

        if (notifications.Count == 0) return;

        foreach (var notification in notifications)
            notification.MarkAsSending();

        await unitOfWork.SaveChangesAsync(ct);

        int sent = 0;
        foreach (var notification in notifications)
        {
            try
            {
                var result = await sender.SendAsync(notification, ct);

                if (result.Success)
                {
                    notification.MarkAsSent(result.ExternalId, DateTime.UtcNow);
                    sent++;
                }
                else
                {
                    notification.MarkAsFailed(result.ErrorMessage ?? "Unknown error");
                }
            }
            catch (Exception ex)
            {
                notification.MarkAsFailed(ex.Message);
                _logger.LogWarning(ex, "Failed to send notification {Id}", notification.Id);
            }
        }

        await unitOfWork.SaveChangesAsync(ct);

        if (sent > 0)
            _logger.LogInformation("Processed {Sent} notifications", sent);
    }
}
