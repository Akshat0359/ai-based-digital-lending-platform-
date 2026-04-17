using VelocityCredit.Application.Abstractions.Repositories.Lending;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace VelocityCredit.Infrastructure.Repositories.Lending;

public class BorrowerRepository : BaseRepository<Borrower>, IBorrowerRepository
{
    public BorrowerRepository(ApplicationDbContext context) : base(context) { }

    public async Task<Borrower?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await DbSet.FirstOrDefaultAsync(b => b.Id == id, cancellationToken);

    public async Task<Borrower?> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking().FirstOrDefaultAsync(b => b.UserId == userId, cancellationToken);

    public Task<Borrower> AddAsync(Borrower borrower, CancellationToken cancellationToken = default)
    {
        DbSet.Add(borrower);
        return Task.FromResult(borrower);
    }

    public Task UpdateAsync(Borrower borrower, byte[] originalRowVersion, CancellationToken cancellationToken = default)
    {
        SetOriginalRowVersion(borrower, originalRowVersion);
        DbSet.Update(borrower);
        return Task.CompletedTask;
    }

    public async Task<bool> ExistsByUserIdAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking().AnyAsync(b => b.UserId == userId, cancellationToken);

    public async Task<bool> ExistsByPanNumberAsync(string panNumber, CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking().AnyAsync(b => b.PanNumber == panNumber, cancellationToken);

    public async Task<bool> ExistsByPanNumberExcludingAsync(string panNumber, Guid excludeId, CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking().AnyAsync(b => b.PanNumber == panNumber && b.Id != excludeId, cancellationToken);

    public async Task<(IEnumerable<Borrower> Items, int TotalCount)> GetAdminQueueAsync(
        KycStatus? kycStatus,
        string? search,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = DbSet.AsNoTracking().AsQueryable();

        if (kycStatus.HasValue)
            query = query.Where(b => b.KycStatus == kycStatus.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(b =>
                EF.Functions.Like(b.FirstName, $"%{term}%") ||
                EF.Functions.Like(b.LastName, $"%{term}%") ||
                EF.Functions.Like(b.Email, $"%{term}%") ||
                EF.Functions.Like(b.PhoneNumber, $"%{term}%") ||
                EF.Functions.Like(b.PanNumber, $"%{term}%"));
        }

        // Ordering: Submitted (pending review) surfaces first, followed by all
        // other statuses grouped together (Pending, Verified, Rejected are
        // treated equally in this secondary bucket). Within each bucket rows
        // are newest-submission-first, with creation time as the final
        // tiebreaker for profiles that have never been submitted.
        query = query
            .OrderBy(b => b.KycStatus == KycStatus.Submitted ? 0 : 1)
            .ThenByDescending(b => b.KycSubmittedAt)
            .ThenByDescending(b => b.CreatedAtUtc);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }
}
