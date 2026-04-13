using VelocityCredit.Domain.Entities.Analytics;

namespace VelocityCredit.Application.Abstractions.Repositories.Analytics;

/// <summary>Repository for transaction log data access.</summary>
public interface ITransactionLogRepository
{
    Task<TransactionLog?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Loads the transaction log with its child records.</summary>
    Task<TransactionLog?> GetByIdWithRecordsAsync(Guid id, CancellationToken cancellationToken = default);

    Task<(IEnumerable<TransactionLog> Items, int TotalCount)> GetByUserIdAsync(
        Guid userId, int pageNumber, int pageSize,
        CancellationToken cancellationToken = default);

    Task<TransactionLog> AddAsync(TransactionLog log, CancellationToken cancellationToken = default);
    Task UpdateAsync(TransactionLog log, byte[] originalRowVersion, CancellationToken cancellationToken = default);
}
