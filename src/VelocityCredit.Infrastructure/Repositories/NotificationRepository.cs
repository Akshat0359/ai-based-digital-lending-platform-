using VelocityCredit.Application.Abstractions.Repositories;
using VelocityCredit.Domain.Entities.Notifications;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace VelocityCredit.Infrastructure.Repositories;

public class NotificationRepository : BaseRepository<Notification>, INotificationRepository
{
    public NotificationRepository(ApplicationDbContext context) : base(context) { }

    public async Task<IEnumerable<Notification>> GetQueuedAsync(
        int batchSize, DateTime scheduledBefore,
        CancellationToken cancellationToken = default) =>
        await DbSet
            .Where(n =>
                (n.Status == NotificationStatus.Queued ||
                 (n.Status == NotificationStatus.Failed && n.RetryCount < n.MaxRetries))
                && (n.ScheduledFor == null || n.ScheduledFor <= scheduledBefore))
            .OrderBy(n => n.CreatedAtUtc)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

    public async Task<Notification?> GetByIdAsync(
        Guid id, CancellationToken cancellationToken = default) =>
        await DbSet.FirstOrDefaultAsync(n => n.Id == id, cancellationToken);

    public async Task<(IEnumerable<Notification> Items, int TotalCount)> GetByUserIdAsync(
        Guid userId, int pageNumber, int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = DbSet.AsNoTracking().Where(n => n.UserId == userId);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(n => n.CreatedAtUtc)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public Task<Notification> AddAsync(Notification notification, CancellationToken cancellationToken = default)
    {
        DbSet.Add(notification);
        return Task.FromResult(notification);
    }

    public Task UpdateAsync(Notification notification, byte[] originalRowVersion, CancellationToken cancellationToken = default)
    {
        SetOriginalRowVersion(notification, originalRowVersion);
        DbSet.Update(notification);
        return Task.CompletedTask;
    }

    public async Task<int> CountByStatusAsync(NotificationStatus status, CancellationToken cancellationToken = default) =>
        await DbSet.CountAsync(n => n.Status == status, cancellationToken);
}
