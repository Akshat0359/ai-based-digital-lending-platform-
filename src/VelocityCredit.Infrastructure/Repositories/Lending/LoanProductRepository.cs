using VelocityCredit.Application.Abstractions.Repositories.Lending;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace VelocityCredit.Infrastructure.Repositories.Lending;

public class LoanProductRepository : BaseRepository<LoanProduct>, ILoanProductRepository
{
    public LoanProductRepository(ApplicationDbContext context) : base(context) { }

    public async Task<LoanProduct?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public async Task<LoanProduct?> GetByCodeAsync(string code, CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking().FirstOrDefaultAsync(p => p.Code == code, cancellationToken);

    public async Task<IEnumerable<LoanProduct>> GetAllActiveAsync(CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking().Where(p => p.IsActive).OrderBy(p => p.Name).ToListAsync(cancellationToken);

    public async Task<(IEnumerable<LoanProduct> Items, int TotalCount)> GetPagedAsync(
        int pageNumber, int pageSize, LoanProductType? type = null, bool activeOnly = true,
        CancellationToken cancellationToken = default)
    {
        var query = DbSet.AsNoTracking();
        if (activeOnly) query = query.Where(p => p.IsActive);
        if (type.HasValue) query = query.Where(p => p.Type == type.Value);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(p => p.Name)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public Task<LoanProduct> AddAsync(LoanProduct product, CancellationToken cancellationToken = default)
    {
        DbSet.Add(product);
        return Task.FromResult(product);
    }

    public Task UpdateAsync(LoanProduct product, byte[] originalRowVersion, CancellationToken cancellationToken = default)
    {
        SetOriginalRowVersion(product, originalRowVersion);
        DbSet.Update(product);
        return Task.CompletedTask;
    }
}
