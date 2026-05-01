using System.Text.Json;
using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.ValueObjects;

namespace VelocityCredit.Application.Abstractions;

/// <summary>
/// Per-event-type handler invoked by the <see cref="IWebhookDispatcher"/> after
/// signature verification, idempotency check, and persistence of the
/// <see cref="WebhookEvent"/> row. Defined in Phase 02 §10.2.
/// </summary>
/// <remarks>
/// Implementations are registered as scoped services and looked up by
/// <see cref="EventType"/>. New event types are introduced by simply
/// adding a new handler class — no dispatcher changes required.
/// </remarks>
public interface IWebhookEventHandler
{
    /// <summary>
    /// The Razorpay event type this handler processes (e.g. <c>"payment.captured"</c>,
    /// <c>"subscription.charged"</c>). Match is case-insensitive.
    /// </summary>
    string EventType { get; }

    /// <summary>
    /// Process a verified, persisted webhook envelope. The handler may mutate
    /// domain state through the unit of work; the dispatcher commits after a
    /// successful return and persists <see cref="HandlerResult.RelatedEntityType"/>
    /// / <see cref="HandlerResult.RelatedEntityId"/> on the audit row.
    /// </summary>
    /// <remarks>
    /// Throw to indicate the event should be marked <c>Failed</c> in the audit log.
    /// Returning <see cref="HandlerResult.Skipped"/> marks <c>Skipped</c> so the
    /// admin Webhook Inbox shows a non-error reason (e.g. unknown mandate).
    /// </remarks>
    Task<HandlerResult> HandleAsync(
        WebhookEvent record,
        RazorpayEventEnvelope envelope,
        JsonElement payload,
        CancellationToken ct);
}

/// <summary>
/// Outcome of a webhook handler. The dispatcher uses the returned value to
/// transition the persisted <see cref="WebhookEvent"/> through its state machine.
/// </summary>
public sealed record HandlerResult
{
    public HandlerOutcome Outcome { get; init; }
    public string? RelatedEntityType { get; init; }
    public Guid? RelatedEntityId { get; init; }
    public string? SkipReason { get; init; }

    public static HandlerResult Processed(string? relatedEntityType = null, Guid? relatedEntityId = null) =>
        new() { Outcome = HandlerOutcome.Processed, RelatedEntityType = relatedEntityType, RelatedEntityId = relatedEntityId };

    public static HandlerResult Skipped(string reason) =>
        new() { Outcome = HandlerOutcome.Skipped, SkipReason = reason };
}

public enum HandlerOutcome
{
    Processed,
    Skipped,
}
