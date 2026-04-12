using VelocityCredit.Application.Abstractions.Repositories.Analytics;
using VelocityCredit.Domain.Entities.Analytics;
using VelocityCredit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace VelocityCredit.Infrastructure.Repositories.Analytics;

public class TransactionLogRepository : BaseRepository<TransactionLog>, ITransactionLogRepository
{
    public TransactionLogRepository(ApplicationDbContext context) : base(context) { }

    public async Task<TransactionLog?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await DbSet.FirstOrDefaultAsync(l => l.Id == id, cancellationToken);

    public async Task<TransactionLog?> GetByIdWithRecordsAsync(Guid id, CancellationToken cancellationToken = default) =>
        await DbSet
            .Include(l => l.TransactionRecords.OrderBy(r => r.RowNumber))
            .Include(l => l.FinancialStatement)
            .FirstOrDefaultAsync(l => l.Id == id, cancellationToken);

    public async Task<(IEnumerable<TransactionLog> Items, int TotalCount)> GetByUserIdAsync(
        Guid userId, int pageNumber, int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = DbSet.AsNoTracking().Where(l => l.UserId == userId);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(l => l.CreatedAtUtc)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public Task<TransactionLog> AddAsync(TransactionLog log, CancellationToken cancellationToken = default)
    {
        DbSet.Add(log);
        return Task.FromResult(log);
    }

    public Task UpdateAsync(TransactionLog log, byte[] originalRowVersion, CancellationToken cancellationToken = default)
    {
        SetOriginalRowVersion(log, originalRowVersion);
        DbSet.Update(log);
        return Task.CompletedTask;
    }
}
