using Microsoft.EntityFrameworkCore;
using VelocityCredit.Application.Abstractions.Repositories.Admin;
using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Infrastructure.Persistence;

namespace VelocityCredit.Infrastructure.Repositories.Admin;

/// <summary>
/// EF Core implementation of <see cref="IWebhookEventRepository"/>. Phase 02 §10.1.
/// </summary>
public class WebhookEventRepository : BaseRepository<WebhookEvent>, IWebhookEventRepository
{
    public WebhookEventRepository(ApplicationDbContext context) : base(context) { }

    public async Task<WebhookEvent?> GetByRazorpayEventIdAsync(
        string razorpayEventId, CancellationToken ct = default) =>
        await DbSet.FirstOrDefaultAsync(e => e.RazorpayEventId == razorpayEventId, ct);

    public async Task<WebhookEvent?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        await DbSet.FirstOrDefaultAsync(e => e.Id == id, ct);

    public async Task<WebhookEvent> AddAsync(WebhookEvent record, CancellationToken ct = default)
    {
        await DbSet.AddAsync(record, ct);
        return record;
    }

    public async Task<(IReadOnlyList<WebhookEvent> Items, int TotalCount)> ListAsync(
        WebhookEventStatus? status,
        string? eventType,
        DateTime? receivedFrom,
        DateTime? receivedTo,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default)
    {
        var query = DbSet.AsNoTracking();

        if (status.HasValue)
            query = query.Where(e => e.Status == status.Value);
        if (!string.IsNullOrWhiteSpace(eventType))
            query = query.Where(e => e.EventType == eventType);
        if (receivedFrom.HasValue)
            query = query.Where(e => e.ReceivedAt >= receivedFrom.Value);
        if (receivedTo.HasValue)
            query = query.Where(e => e.ReceivedAt <= receivedTo.Value);

        var totalCount = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(e => e.ReceivedAt)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }
}
