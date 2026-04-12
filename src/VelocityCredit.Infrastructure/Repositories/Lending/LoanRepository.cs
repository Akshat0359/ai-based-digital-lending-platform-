using VelocityCredit.Application.Abstractions.Repositories.Lending;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace VelocityCredit.Infrastructure.Repositories.Lending;

public class LoanRepository : BaseRepository<Loan>, ILoanRepository
{
    public LoanRepository(ApplicationDbContext context) : base(context) { }

    public async Task<Loan?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await DbSet.FirstOrDefaultAsync(l => l.Id == id, cancellationToken);

    public async Task<Loan?> GetByIdWithDetailsAsync(Guid id, CancellationToken cancellationToken = default) =>
        await DbSet
            .Include(l => l.Emis.OrderBy(e => e.InstallmentNumber))
            .Include(l => l.StatusHistory.OrderBy(h => h.ChangedAt))
            .Include(l => l.Application)
            .FirstOrDefaultAsync(l => l.Id == id, cancellationToken);

    public async Task<Loan?> GetByApplicationIdAsync(Guid applicationId, CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking().FirstOrDefaultAsync(l => l.ApplicationId == applicationId, cancellationToken);

    public async Task<(IEnumerable<Loan> Items, int TotalCount)> GetByBorrowerIdAsync(
        Guid borrowerId, LoanStatus? status, int pageNumber, int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = DbSet.AsNoTracking().Where(l => l.BorrowerId == borrowerId);
        if (status.HasValue) query = query.Where(l => l.Status == status.Value);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(l => l.CreatedAtUtc)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public Task<Loan> AddAsync(Loan loan, CancellationToken cancellationToken = default)
    {
        DbSet.Add(loan);
        return Task.FromResult(loan);
    }

    public Task UpdateAsync(Loan loan, byte[] originalRowVersion, CancellationToken cancellationToken = default)
    {
        SetOriginalRowVersion(loan, originalRowVersion);
        DbSet.Update(loan);
        return Task.CompletedTask;
    }

    public async Task<int> GetNextLoanNumberSequenceAsync(CancellationToken cancellationToken = default)
    {
        var result = await Context.Database
            .SqlQueryRaw<int>("SELECT NEXT VALUE FOR dbo.LoanNumberSeq")
            .ToListAsync(cancellationToken);
        return result[0];
    }
}
