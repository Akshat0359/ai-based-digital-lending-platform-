namespace VelocityCredit.Domain.Enums;

/// <summary>
/// Lifecycle status of an inbound Razorpay <c>WebhookEvent</c>.
/// </summary>
/// <remarks>
/// State machine (see <c>01-OVERVIEW_AND_DOMAIN.md</c> §6.1):
/// <code>
/// Received → Dispatched → Processed
///                │
///                ├──→ Failed   (handler threw; admin can retry)
///                └──→ Skipped  (duplicate event ID, or no handler registered)
///
/// Failed → Dispatched (manual retry from admin UI)
/// Failed → Skipped    (manual mark-as-handled)
/// </code>
/// </remarks>
public enum WebhookEventStatus
{
    /// <summary>Persisted but not yet handed to a handler.</summary>
    Received = 0,

    /// <summary>Currently being executed by a handler.</summary>
    Dispatched = 1,

    /// <summary>Handler completed successfully.</summary>
    Processed = 2,

    /// <summary>Handler threw; admin may retry from the Webhook Inbox.</summary>
    Failed = 3,

    /// <summary>Duplicate event id, no registered handler, or manually marked-as-handled.</summary>
    Skipped = 4,
}
