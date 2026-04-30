using System.Text.Json;

namespace VelocityCredit.Domain.ValueObjects;

/// <summary>
/// Immutable, parsed view of a Razorpay webhook envelope. Created after HMAC
/// verification; consumed by <c>IWebhookDispatcher</c> and individual
/// <c>IWebhookEventHandler</c> implementations.
/// </summary>
/// <remarks>
/// Razorpay's webhook envelope shape (simplified):
/// <code>
/// {
///   "id":         "evt_abc123",
///   "entity":     "event",
///   "account_id": "acc_LiveAccountID",
///   "event":      "payment.captured",
///   "contains":   ["payment"],
///   "payload":    { "payment": { "entity": { ... } } },
///   "created_at": 1700000000
/// }
/// </code>
/// <para>
/// <see cref="Payload"/> is left as a <see cref="JsonElement"/>; individual handlers
/// destructure the slice they care about (e.g. <c>payload.payment.entity</c>).
/// </para>
/// </remarks>
public sealed record RazorpayEventEnvelope(
    string Id,
    string Event,
    string? AccountId,
    IReadOnlyList<string> Contains,
    DateTimeOffset CreatedAt,
    JsonElement Payload,
    string RawBody,
    string Signature)
{
    /// <summary>True when the envelope advertises that it carries the named entity slice.</summary>
    public bool HasEntity(string entityName) =>
        !string.IsNullOrWhiteSpace(entityName)
        && Contains is not null
        && Contains.Any(c => string.Equals(c, entityName, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Returns <c>payload[<paramref name="entityName"/>].entity</c> if present, otherwise
    /// the empty / null <see cref="JsonElement"/>. Convenience helper for handlers.
    /// Returns <c>default</c> for null/blank <paramref name="entityName"/>.
    /// </summary>
    public JsonElement TryGetEntity(string entityName)
    {
        if (string.IsNullOrWhiteSpace(entityName))
            return default;
        if (Payload.ValueKind != JsonValueKind.Object)
            return default;
        if (!Payload.TryGetProperty(entityName, out var slice))
            return default;
        if (slice.ValueKind != JsonValueKind.Object)
            return slice;
        return slice.TryGetProperty("entity", out var entity) ? entity : slice;
    }
}
