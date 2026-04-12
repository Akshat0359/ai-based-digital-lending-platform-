using VelocityCredit.Application.Abstractions.Repositories.Lending;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace VelocityCredit.Infrastructure.Repositories.Lending;

public class LoanApplicationRepository : BaseRepository<LoanApplication>, ILoanApplicationRepository
{
    public LoanApplicationRepository(ApplicationDbContext context) : base(context) { }

    public async Task<LoanApplication?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await DbSet.FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

    public async Task<LoanApplication?> GetByIdWithDetailsAsync(Guid id, CancellationToken cancellationToken = default) =>
        await DbSet
            .Include(a => a.Borrower)
            .Include(a => a.LoanProduct)
            .Include(a => a.Documents)
            .Include(a => a.Guarantors)
            .Include(a => a.StatusHistory.OrderBy(h => h.ChangedAt))
            .FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

    public async Task<(IEnumerable<LoanApplication> Items, int TotalCount)> GetByBorrowerIdAsync(
        Guid borrowerId, ApplicationStatus? status, int pageNumber, int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = DbSet.AsNoTracking().Where(a => a.BorrowerId == borrowerId);
        if (status.HasValue) query = query.Where(a => a.Status == status.Value);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(a => a.CreatedAtUtc)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Include(a => a.LoanProduct)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<(IEnumerable<LoanApplication> Items, int TotalCount)> GetPendingForReviewAsync(
        ApplicationStatus? status, DateTime? dateFrom, DateTime? dateTo,
        decimal? minAmount, decimal? maxAmount,
        string? sortBy, bool ascending,
        int pageNumber, int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = DbSet.AsNoTracking()
            .Include(a => a.Borrower)
            .Include(a => a.LoanProduct)
            .AsQueryable();

        if (status.HasValue) query = query.Where(a => a.Status == status.Value);
        if (dateFrom.HasValue) query = query.Where(a => a.SubmittedAt >= dateFrom.Value);
        if (dateTo.HasValue) query = query.Where(a => a.SubmittedAt <= dateTo.Value);
        if (minAmount.HasValue) query = query.Where(a => a.RequestedAmount >= minAmount.Value);
        if (maxAmount.HasValue) query = query.Where(a => a.RequestedAmount <= maxAmount.Value);

        query = (sortBy?.ToLowerInvariant(), ascending) switch
        {
            ("amount", true)  => query.OrderBy(a => a.RequestedAmount),
            ("amount", false) => query.OrderByDescending(a => a.RequestedAmount),
            ("submittedat", true)  => query.OrderBy(a => a.SubmittedAt),
            ("submittedat", false) => query.OrderByDescending(a => a.SubmittedAt),
            _ => query.OrderByDescending(a => a.SubmittedAt),
        };

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public Task<LoanApplication> AddAsync(LoanApplication application, CancellationToken cancellationToken = default)
    {
        DbSet.Add(application);
        return Task.FromResult(application);
    }

    public Task UpdateAsync(LoanApplication application, byte[] originalRowVersion, CancellationToken cancellationToken = default)
    {
        SetOriginalRowVersion(application, originalRowVersion);
        DbSet.Update(application);
        return Task.CompletedTask;
    }

    public async Task<int> GetNextApplicationNumberSequenceAsync(CancellationToken cancellationToken = default)
    {
        var result = await Context.Database
            .SqlQueryRaw<int>("SELECT NEXT VALUE FOR dbo.ApplicationNumberSeq")
            .ToListAsync(cancellationToken);
        return result[0];
    }
}
