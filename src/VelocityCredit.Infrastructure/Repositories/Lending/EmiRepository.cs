using VelocityCredit.Application.Abstractions.Repositories.Lending;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace VelocityCredit.Infrastructure.Repositories.Lending;

public class EmiRepository : BaseRepository<Emi>, IEmiRepository
{
    public EmiRepository(ApplicationDbContext context) : base(context) { }

    public async Task<IEnumerable<Emi>> GetByLoanIdAsync(Guid loanId, CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking()
            .Where(e => e.LoanId == loanId)
            .OrderBy(e => e.InstallmentNumber)
            .ToListAsync(cancellationToken);

    public async Task<IEnumerable<Emi>> GetOverdueAsync(DateOnly asOfDate, CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking()
            .Where(e => e.DueDate < asOfDate && e.Status == EmiStatus.Due)
            .OrderBy(e => e.DueDate)
            .ToListAsync(cancellationToken);

    public async Task<IEnumerable<Emi>> GetDueAsync(DateOnly asOfDate, CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking()
            .Where(e => e.DueDate == asOfDate && e.Status == EmiStatus.Upcoming)
            .OrderBy(e => e.LoanId)
            .ToListAsync(cancellationToken);

    public Task UpdateAsync(Emi emi, byte[] originalRowVersion, CancellationToken cancellationToken = default)
    {
        SetOriginalRowVersion(emi, originalRowVersion);
        DbSet.Update(emi);
        return Task.CompletedTask;
    }

    public Task AddRangeAsync(IEnumerable<Emi> emis, CancellationToken cancellationToken = default)
    {
        DbSet.AddRange(emis);
        return Task.CompletedTask;
    }
}
