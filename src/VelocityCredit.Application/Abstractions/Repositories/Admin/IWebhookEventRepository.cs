using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Abstractions.Repositories.Admin;

/// <summary>
/// Repository for the append-only inbound Razorpay webhook audit log.
/// Phase 02 §10.1, §10.5.
/// </summary>
public interface IWebhookEventRepository
{
    /// <summary>
    /// Looks up an event by its Razorpay-side <c>id</c>. Used for idempotent
    /// replay handling — duplicates are short-circuited as <c>Skipped</c>.
    /// </summary>
    Task<WebhookEvent?> GetByRazorpayEventIdAsync(string razorpayEventId, CancellationToken ct = default);

    /// <summary>Returns the event by its primary key.</summary>
    Task<WebhookEvent?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Appends a new audit row.</summary>
    Task<WebhookEvent> AddAsync(WebhookEvent record, CancellationToken ct = default);

    /// <summary>
    /// Returns a paginated slice of events for the admin Webhook Inbox screen.
    /// </summary>
    Task<(IReadOnlyList<WebhookEvent> Items, int TotalCount)> ListAsync(
        WebhookEventStatus? status,
        string? eventType,
        DateTime? receivedFrom,
        DateTime? receivedTo,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default);
}
