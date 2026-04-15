using VelocityCredit.Application.Abstractions.Repositories.Admin;
using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace VelocityCredit.Infrastructure.Repositories.Admin;

/// <summary>Repository for admin notification preferences (one per admin user).</summary>
public class AdminNotificationPreferenceRepository
    : BaseRepository<AdminNotificationPreference>, IAdminNotificationPreferenceRepository
{
    public AdminNotificationPreferenceRepository(ApplicationDbContext context) : base(context) { }

    public async Task<AdminNotificationPreference?> GetByAdminUserIdAsync(
        Guid adminUserId, CancellationToken ct = default)
    {
        return await DbSet.FirstOrDefaultAsync(p => p.AdminUserId == adminUserId, ct);
    }

    public async Task<IReadOnlyList<AdminNotificationPreference>> GetAllAsync(
        CancellationToken ct = default)
    {
        return await DbSet
            .AsNoTracking()
            .ToListAsync(ct);
    }

    public async Task UpsertAsync(AdminNotificationPreference preference, CancellationToken ct = default)
    {
        var existing = await DbSet
            .FirstOrDefaultAsync(p => p.AdminUserId == preference.AdminUserId, ct);

        if (existing is null)
        {
            DbSet.Add(preference);
        }
        else
        {
            // Preserve identity and concurrency properties before bulk-copying.
            var preservedId = existing.Id;
            var preservedRowVersion = existing.RowVersion;

            Context.Entry(existing).CurrentValues.SetValues(preference);

            // Restore immutable identity/concurrency properties
            existing.Id = preservedId;
            existing.RowVersion = preservedRowVersion;
        }
    }
}
