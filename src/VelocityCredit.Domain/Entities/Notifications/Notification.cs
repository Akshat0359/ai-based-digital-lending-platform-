using VelocityCredit.Domain.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Domain.Entities.Notifications;

/// <summary>
/// Queued notification record for email/SMS delivery.
/// Provides audit trail and retry capability for failed deliveries.
/// </summary>
public class Notification : BaseEntity
{
    // ── Recipient ─────────────────────────────────────────────────────────────
    public Guid UserId { get; set; }
    public NotificationChannel Channel { get; set; }
    public NotificationType Type { get; set; }
    public string? Subject { get; set; }
    public string Body { get; set; } = string.Empty;
    /// <summary>Email address or phone number.</summary>
    public string Recipient { get; set; } = string.Empty;

    // ── Delivery Status ───────────────────────────────────────────────────────
    public NotificationStatus Status { get; set; } = NotificationStatus.Queued;
    /// <summary>SendGrid message ID or SMS provider ID.</summary>
    public string? ExternalId { get; set; }
    public string? FailureReason { get; set; }
    public int RetryCount { get; set; }
    public int MaxRetries { get; set; } = 3;
    public DateTime? SentAt { get; set; }

    // ── Scheduling ────────────────────────────────────────────────────────────
    /// <summary>For scheduled notifications (e.g., EMI reminder 3 days before due date).</summary>
    public DateTime? ScheduledFor { get; set; }

    // ── Related Entity ────────────────────────────────────────────────────────
    /// <summary>"Payment", "Loan", "Emi" — for linking.</summary>
    public string? RelatedEntityType { get; set; }
    public Guid? RelatedEntityId { get; set; }

    // ── Admin Retry ───────────────────────────────────────────────────────────
    /// <summary>Admin user who triggered the manual retry.</summary>
    public Guid? RetryInitiatedBy { get; set; }

    /// <summary>Admin-provided reason for retry.</summary>
    public string? RetryReason { get; set; }

    // ── Domain Methods ────────────────────────────────────────────────────────

    /// <summary>
    /// Transitions Queued → Sending (or Failed → Sending if retries remain).
    /// Increments RetryCount.
    /// </summary>
    public void MarkAsSending()
    {
        if (Status == NotificationStatus.Queued ||
            (Status == NotificationStatus.Failed && RetryCount < MaxRetries))
        {
            Status = NotificationStatus.Sending;
            RetryCount++;
            return;
        }

        throw new InvalidOperationException(
            $"Cannot send notification from status '{Status}' (retries: {RetryCount}/{MaxRetries}).");
    }

    /// <summary>Transitions Sending → Sent.</summary>
    public void MarkAsSent(string? externalId, DateTime sentAt)
    {
        if (Status != NotificationStatus.Sending)
            throw new InvalidOperationException(
                $"Cannot mark notification as sent from status '{Status}'.");

        Status = NotificationStatus.Sent;
        ExternalId = externalId;
        SentAt = sentAt;
        FailureReason = null;
    }

    /// <summary>Transitions Sending → Failed. Can be retried if RetryCount &lt; MaxRetries.</summary>
    public void MarkAsFailed(string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        if (Status != NotificationStatus.Sending)
            throw new InvalidOperationException(
                $"Cannot fail notification from status '{Status}'.");

        Status = NotificationStatus.Failed;
        FailureReason = reason;
    }
}
