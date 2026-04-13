using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Contracts.Notifications;

/// <summary>Notification summary for list views.</summary>
public sealed class NotificationDto
{
    public Guid Id { get; init; }
    public NotificationType Type { get; init; }
    public NotificationChannel Channel { get; init; }
    public string? Subject { get; init; }
    public string Body { get; init; } = string.Empty;
    public bool IsRead { get; init; }
    public DateTime CreatedAtUtc { get; init; }
    public string? RelatedEntityType { get; init; }
    public Guid? RelatedEntityId { get; init; }
}

/// <summary>Unread notification count response.</summary>
public sealed class UnreadCountDto
{
    public int Count { get; init; }
}
