using VelocityCredit.Application.Abstractions.Repositories.Analytics;
using VelocityCredit.Domain.Entities.Analytics;
using VelocityCredit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace VelocityCredit.Infrastructure.Repositories.Analytics;

public class FinancialStatementRepository : BaseRepository<FinancialStatement>, IFinancialStatementRepository
{
    public FinancialStatementRepository(ApplicationDbContext context) : base(context) { }

    public async Task<FinancialStatement?> GetByTransactionLogIdAsync(Guid logId, CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking().FirstOrDefaultAsync(s => s.TransactionLogId == logId, cancellationToken);

    public async Task<IEnumerable<FinancialStatement>> GetByBorrowerIdAsync(
        Guid borrowerId, CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking()
            .Where(s => s.BorrowerId == borrowerId)
            .OrderByDescending(s => s.GeneratedAt)
            .ToListAsync(cancellationToken);

    public Task<FinancialStatement> AddAsync(FinancialStatement statement, CancellationToken cancellationToken = default)
    {
        DbSet.Add(statement);
        return Task.FromResult(statement);
    }

    public Task UpdateAsync(FinancialStatement statement, byte[] originalRowVersion, CancellationToken cancellationToken = default)
    {
        SetOriginalRowVersion(statement, originalRowVersion);
        DbSet.Update(statement);
        return Task.CompletedTask;
    }
}
