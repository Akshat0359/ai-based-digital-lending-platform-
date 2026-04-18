using VelocityCredit.Domain.Entities.Notifications;

namespace VelocityCredit.Application.Abstractions.Repositories;

/// <summary>Repository for notification data access.</summary>
public interface INotificationRepository
{
    /// <summary>Returns queued notifications scheduled before the given cutoff, up to the batch size.</summary>
    Task<IEnumerable<Notification>> GetQueuedAsync(int batchSize, DateTime scheduledBefore, CancellationToken cancellationToken = default);

    /// <summary>Loads a single notification by its identifier.</summary>
    Task<Notification?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<(IEnumerable<Notification> Items, int TotalCount)> GetByUserIdAsync(
        Guid userId, int pageNumber, int pageSize,
        CancellationToken cancellationToken = default);

    Task<Notification> AddAsync(Notification notification, CancellationToken cancellationToken = default);
    Task UpdateAsync(Notification notification, byte[] originalRowVersion, CancellationToken cancellationToken = default);

    /// <summary>Returns the count of notifications matching the specified status.</summary>
    Task<int> CountByStatusAsync(Domain.Enums.NotificationStatus status, CancellationToken cancellationToken = default);
}
