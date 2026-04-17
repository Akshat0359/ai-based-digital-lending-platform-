using VelocityCredit.Application.Abstractions.Repositories.Analytics;
using VelocityCredit.Domain.Entities.Analytics;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace VelocityCredit.Infrastructure.Repositories.Analytics;

public class TransactionRecordRepository : BaseRepository<TransactionRecord>, ITransactionRecordRepository
{
    public TransactionRecordRepository(ApplicationDbContext context) : base(context) { }

    public async Task<(IEnumerable<TransactionRecord> Items, int TotalCount)> GetByLogIdAsync(
        Guid logId, string? category, DateOnly? dateFrom, DateOnly? dateTo, TransactionType? type,
        int pageNumber, int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = DbSet.AsNoTracking().Where(r => r.TransactionLogId == logId);

        if (!string.IsNullOrWhiteSpace(category))
            query = query.Where(r => r.Category == category || r.UserCategoryOverride == category);
        if (dateFrom.HasValue)
            query = query.Where(r => r.TransactionDate >= dateFrom.Value);
        if (dateTo.HasValue)
            query = query.Where(r => r.TransactionDate <= dateTo.Value);
        if (type.HasValue)
            query = query.Where(r => r.TransactionType == type.Value);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(r => r.TransactionDate)
            .ThenBy(r => r.RowNumber)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<TransactionRecord?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await DbSet.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

    public Task AddRangeAsync(IEnumerable<TransactionRecord> records, CancellationToken cancellationToken = default)
    {
        DbSet.AddRange(records);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(TransactionRecord record, byte[] originalRowVersion, CancellationToken cancellationToken = default)
    {
        SetOriginalRowVersion(record, originalRowVersion);
        DbSet.Update(record);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<TransactionRecord>> GetAllByLogIdAsync(
        Guid logId, CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking()
            .Where(r => r.TransactionLogId == logId)
            .OrderBy(r => r.TransactionDate)
            .ThenBy(r => r.RowNumber)
            .ToListAsync(cancellationToken);
}
