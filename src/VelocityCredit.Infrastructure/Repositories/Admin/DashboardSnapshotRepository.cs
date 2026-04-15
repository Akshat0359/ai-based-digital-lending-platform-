using VelocityCredit.Application.Abstractions.Repositories.Admin;
using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace VelocityCredit.Infrastructure.Repositories.Admin;

/// <summary>Repository for pre-computed dashboard metric snapshots.</summary>
public class DashboardSnapshotRepository : BaseRepository<DashboardSnapshot>, IDashboardSnapshotRepository
{
    public DashboardSnapshotRepository(ApplicationDbContext context) : base(context) { }

    public async Task<DashboardSnapshot?> GetLatestAsync(CancellationToken ct = default)
    {
        return await DbSet
            .AsNoTracking()
            .OrderByDescending(s => s.SnapshotDate)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<DashboardSnapshot?> GetByDateAsync(DateOnly date, CancellationToken ct = default)
    {
        return await DbSet.FirstOrDefaultAsync(s => s.SnapshotDate == date, ct);
    }

    public async Task UpsertAsync(DashboardSnapshot snapshot, CancellationToken ct = default)
    {
        var existing = await DbSet
            .FirstOrDefaultAsync(s => s.SnapshotDate == snapshot.SnapshotDate, ct);

        if (existing is null)
        {
            DbSet.Add(snapshot);
        }
        else
        {
            // Preserve identity and concurrency properties before bulk-copying metric values.
            var preservedId = existing.Id;
            var preservedRowVersion = existing.RowVersion;
            var preservedSnapshotDate = existing.SnapshotDate;

            Context.Entry(existing).CurrentValues.SetValues(snapshot);

            // Restore immutable identity/concurrency properties
            existing.Id = preservedId;
            existing.RowVersion = preservedRowVersion;
            // SnapshotDate has private set, so SetValues won't overwrite it
            // (the value is the same since we queried by it), but be explicit:
            Context.Entry(existing).Property(nameof(DashboardSnapshot.SnapshotDate))
                .CurrentValue = preservedSnapshotDate;
        }
    }
}
