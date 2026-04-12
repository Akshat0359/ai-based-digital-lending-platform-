using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Notifications.Commands;

/// <summary>Internal command to queue a notification. Not exposed via API.</summary>
public record QueueNotificationCommand(
    Guid UserId,
    NotificationChannel Channel,
    NotificationType Type,
    string? Subject,
    string Body,
    string Recipient,
    string? RelatedEntityType,
    Guid? RelatedEntityId,
    DateTime? ScheduledFor
) : IRequest<Result<Guid>>;

/// <summary>Background job command to process queued notifications.</summary>
public record ProcessNotificationQueueCommand(
    int BatchSize = 50
) : IRequest<Result<int>>;
