namespace VelocityCredit.Domain.Enums;

/// <summary>Delivery status of a notification.</summary>
public enum NotificationStatus
{
    Queued = 0,
    Sending = 1,
    Sent = 2,
    Failed = 3,
}
