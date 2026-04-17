using VelocityCredit.Domain.Entities.Analytics;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Abstractions.Repositories.Analytics;

/// <summary>Repository for individual transaction record data access.</summary>
public interface ITransactionRecordRepository
{
    Task<(IEnumerable<TransactionRecord> Items, int TotalCount)> GetByLogIdAsync(
        Guid logId, string? category, DateOnly? dateFrom, DateOnly? dateTo, TransactionType? type,
        int pageNumber, int pageSize,
        CancellationToken cancellationToken = default);

    Task<TransactionRecord?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task AddRangeAsync(IEnumerable<TransactionRecord> records, CancellationToken cancellationToken = default);
    Task UpdateAsync(TransactionRecord record, byte[] originalRowVersion, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns every parsed transaction record belonging to the supplied
    /// transaction log, without pagination. Used by statement regeneration
    /// and orchestration flows that need the full list of records.
    /// </summary>
    Task<IReadOnlyList<TransactionRecord>> GetAllByLogIdAsync(
        Guid logId, CancellationToken cancellationToken = default);
}
