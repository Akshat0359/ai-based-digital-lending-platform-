using VelocityCredit.Domain.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Domain.Entities.Admin;

/// <summary>
/// Append-only audit row for every inbound Razorpay webhook delivery.
/// Provides idempotency (via <see cref="RazorpayEventId"/>), retry, and replay
/// capabilities for the admin Webhook Inbox.
/// </summary>
/// <remarks>
/// <para>State machine (see <c>01-OVERVIEW_AND_DOMAIN.md</c> §6.1):</para>
/// <code>
/// Received → Dispatched → Processed
///                │
///                ├──→ Failed   (handler threw; admin can retry)
///                └──→ Skipped  (duplicate event ID, or no handler registered)
///
/// Failed → Dispatched (manual retry from admin UI)
/// Failed → Skipped    (manual mark-as-handled)
/// </code>
/// <para>
/// Append-only: rows are never deleted; old rows are archived after 13 months.
/// Soft-delete columns inherited from <see cref="BaseEntity"/> are retained so the
/// schema is uniform, but Phase-02 EF configuration suppresses delete operations.
/// </para>
/// </remarks>
public class WebhookEvent : BaseEntity
{
    /// <summary>Maximum size of <see cref="RawBody"/> persisted (Razorpay payloads are well under this).</summary>
    public const int MaxRawBodyBytes = 64 * 1024; // 64 KB

    /// <summary>Maximum stack-trace excerpt persisted in <see cref="LastError"/>.</summary>
    public const int MaxLastErrorChars = 4_000;

    // ── Razorpay Identity ─────────────────────────────────────────────────────
    /// <summary>
    /// Top-level <c>id</c> field from the verified webhook JSON body. Razorpay does
    /// not transmit this as a header — only <c>X-Razorpay-Signature</c> — so the
    /// dispatcher extracts it after HMAC verification. Backed by a unique index;
    /// duplicate inserts indicate a redelivery and are treated as
    /// <see cref="WebhookEventStatus.Skipped"/>.
    /// </summary>
    public string RazorpayEventId { get; set; } = string.Empty;

    /// <summary>e.g. <c>payment.captured</c>, <c>subscription.charged</c>.</summary>
    public string EventType { get; set; } = string.Empty;

    /// <summary><c>account_id</c> field from the envelope, when present.</summary>
    public string? AccountId { get; set; }

    // ── Raw Payload ───────────────────────────────────────────────────────────
    /// <summary>The verified raw JSON body (max <see cref="MaxRawBodyBytes"/>).</summary>
    public string RawBody { get; set; } = string.Empty;

    /// <summary>The <c>X-Razorpay-Signature</c> header value that was verified.</summary>
    public string Signature { get; set; } = string.Empty;

    // ── Processing Lifecycle ──────────────────────────────────────────────────
    public DateTime ReceivedAt { get; set; }

    /// <summary>Set when the handler succeeds, fails, or is skipped (terminal/in-progress timestamp).</summary>
    public DateTime? ProcessedAt { get; set; }

    public WebhookEventStatus Status { get; set; } = WebhookEventStatus.Received;

    public int AttemptCount { get; set; }

    /// <summary>Truncated stack trace from the last failed dispatch.</summary>
    public string? LastError { get; set; }

    // ── Cross-References ──────────────────────────────────────────────────────
    /// <summary>e.g. <c>Payment</c>, <c>Mandate</c>, <c>Refund</c>, <c>Transfer</c>, <c>Dispute</c>.</summary>
    public string? RelatedEntityType { get; set; }

    /// <summary>FK to whichever domain row this event mutated.</summary>
    public Guid? RelatedEntityId { get; set; }

    // ── Domain Methods ────────────────────────────────────────────────────────

    /// <summary>Factory for a fresh inbound webhook envelope (status = Received).</summary>
    public static WebhookEvent Receive(
        string razorpayEventId,
        string eventType,
        string? accountId,
        string rawBody,
        string signature,
        DateTime receivedAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(razorpayEventId);
        ArgumentException.ThrowIfNullOrWhiteSpace(eventType);
        ArgumentException.ThrowIfNullOrWhiteSpace(rawBody);
        ArgumentException.ThrowIfNullOrWhiteSpace(signature);

        if (System.Text.Encoding.UTF8.GetByteCount(rawBody) > MaxRawBodyBytes)
            throw new ArgumentException(
                $"Webhook body exceeds maximum size of {MaxRawBodyBytes} bytes.",
                nameof(rawBody));

        return new WebhookEvent
        {
            RazorpayEventId = razorpayEventId,
            EventType = eventType,
            AccountId = accountId,
            RawBody = rawBody,
            Signature = signature,
            ReceivedAt = receivedAt,
            Status = WebhookEventStatus.Received,
            AttemptCount = 0,
        };
    }

    /// <summary>
    /// Transitions <see cref="WebhookEventStatus.Received"/> or
    /// <see cref="WebhookEventStatus.Failed"/> (manual retry) → <see cref="WebhookEventStatus.Dispatched"/>
    /// and increments <see cref="AttemptCount"/>.
    /// </summary>
    public void MarkDispatched()
    {
        if (Status is not (WebhookEventStatus.Received or WebhookEventStatus.Failed))
            throw new InvalidOperationException(
                $"Cannot dispatch a webhook event in status '{Status}'.");

        Status = WebhookEventStatus.Dispatched;
        AttemptCount++;
    }

    /// <summary>
    /// Transitions <see cref="WebhookEventStatus.Dispatched"/> → <see cref="WebhookEventStatus.Processed"/>.
    /// Optionally captures the related entity that this event mutated.
    /// </summary>
    public void MarkProcessed(string? relatedEntityType, Guid? relatedEntityId, DateTime processedAt)
    {
        if (Status != WebhookEventStatus.Dispatched)
            throw new InvalidOperationException(
                $"Cannot mark webhook event as Processed from status '{Status}'.");

        Status = WebhookEventStatus.Processed;
        RelatedEntityType = relatedEntityType;
        RelatedEntityId = relatedEntityId;
        ProcessedAt = processedAt;
        LastError = null;
    }

    /// <summary>
    /// Transitions <see cref="WebhookEventStatus.Dispatched"/> → <see cref="WebhookEventStatus.Failed"/>
    /// and persists a truncated stack trace.
    /// </summary>
    public void MarkFailed(string error, DateTime failedAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(error);

        if (Status != WebhookEventStatus.Dispatched)
            throw new InvalidOperationException(
                $"Cannot mark webhook event as Failed from status '{Status}'.");

        Status = WebhookEventStatus.Failed;
        LastError = error.Length > MaxLastErrorChars
            ? error[..MaxLastErrorChars]
            : error;
        ProcessedAt = failedAt;
    }

    /// <summary>
    /// Transitions <see cref="WebhookEventStatus.Received"/>,
    /// <see cref="WebhookEventStatus.Dispatched"/>, or <see cref="WebhookEventStatus.Failed"/>
    /// → <see cref="WebhookEventStatus.Skipped"/>. Idempotent on re-application.
    /// </summary>
    public void MarkSkipped(string reason, DateTime skippedAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        if (Status == WebhookEventStatus.Skipped)
            return;

        if (Status == WebhookEventStatus.Processed)
            throw new InvalidOperationException(
                "Cannot skip a webhook event that has already been processed.");

        Status = WebhookEventStatus.Skipped;
        LastError = reason.Length > MaxLastErrorChars
            ? reason[..MaxLastErrorChars]
            : reason;
        ProcessedAt = skippedAt;
    }
}
