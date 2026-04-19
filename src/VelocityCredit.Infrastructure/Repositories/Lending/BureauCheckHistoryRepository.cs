using Microsoft.EntityFrameworkCore;
using VelocityCredit.Application.Abstractions.Repositories.Lending;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Infrastructure.Persistence;

namespace VelocityCredit.Infrastructure.Repositories.Lending;

/// <summary>
/// EF-backed repository for <see cref="BureauCheckHistory"/>. Append-only —
/// only <c>AddAsync</c> and read operations are exposed.
/// </summary>
public class BureauCheckHistoryRepository : BaseRepository<BureauCheckHistory>, IBureauCheckHistoryRepository
{
    public BureauCheckHistoryRepository(ApplicationDbContext context) : base(context) { }

    public Task AddAsync(BureauCheckHistory entry, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        DbSet.Add(entry);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<BureauCheckHistory>> GetRecentByBorrowerIdAsync(
        Guid borrowerId,
        int take,
        CancellationToken cancellationToken = default)
    {
        if (take <= 0)
            return Array.Empty<BureauCheckHistory>();

        var rows = await DbSet.AsNoTracking()
            .Where(h => h.BorrowerId == borrowerId)
            .OrderByDescending(h => h.CheckedAtUtc)
            .Take(take)
            .ToListAsync(cancellationToken);

        return rows;
    }
}
