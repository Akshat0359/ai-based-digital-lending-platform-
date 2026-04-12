using VelocityCredit.Domain.Entities.Notifications;

namespace VelocityCredit.Application.Abstractions;

/// <summary>
/// Sends notifications via email, SMS, or other channels.
/// </summary>
public interface INotificationSender
{
    Task<NotificationSendResult> SendAsync(Notification notification, CancellationToken ct = default);
}

public record NotificationSendResult(bool Success, string? ExternalId, string? ErrorMessage);
