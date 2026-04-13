using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Domain.Entities.Notifications;

namespace VelocityCredit.Infrastructure.Services;

/// <summary>
/// Development-mode notification sender that logs instead of sending.
/// Redacts recipient details to prevent PII leakage in logs.
/// </summary>
public class LoggingNotificationSender : INotificationSender
{
    private readonly ILogger<LoggingNotificationSender> _logger;

    public LoggingNotificationSender(ILogger<LoggingNotificationSender> logger)
    {
        _logger = logger;
    }

    public Task<NotificationSendResult> SendAsync(
        Notification notification, CancellationToken ct = default)
    {
        _logger.LogInformation(
            "[DEV] Would send {Channel} notification (Id={NotificationId})",
            notification.Channel, notification.Id);

        return Task.FromResult(new NotificationSendResult(
            Success: true,
            ExternalId: $"dev-{Guid.NewGuid():N}",
            ErrorMessage: null));
    }
}
