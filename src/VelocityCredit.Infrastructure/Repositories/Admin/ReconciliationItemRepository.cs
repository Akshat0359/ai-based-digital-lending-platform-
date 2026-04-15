using VelocityCredit.Application.Abstractions.Repositories.Admin;
using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace VelocityCredit.Infrastructure.Repositories.Admin;

/// <summary>Repository for individual reconciliation line items.</summary>
public class ReconciliationItemRepository : BaseRepository<ReconciliationItem>, IReconciliationItemRepository
{
    public ReconciliationItemRepository(ApplicationDbContext context) : base(context) { }

    public async Task<ReconciliationItem?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        await DbSet
            .Include(i => i.Report)
            .FirstOrDefaultAsync(i => i.Id == id, ct);

    public async Task<(IEnumerable<ReconciliationItem> Items, int TotalCount)> GetByReportIdAsync(
        Guid reportId,
        ReconciliationMatchStatus? matchStatus,
        ReconciliationResolution? resolution,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default)
    {
        if (pageNumber < 1) pageNumber = 1;
        if (pageSize < 1) pageSize = 10;

        var query = DbSet.AsNoTracking().Where(i => i.ReportId == reportId);

        if (matchStatus.HasValue)
            query = query.Where(i => i.MatchStatus == matchStatus.Value);
        if (resolution.HasValue)
            query = query.Where(i => i.Resolution == resolution.Value);

        var totalCount = await query.CountAsync(ct);
        var items = await query
            .OrderBy(i => i.CreatedAtUtc)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<IReadOnlyList<ReconciliationItem>> GetUnresolvedAsync(
        Guid? reportId, CancellationToken ct = default)
    {
        var query = DbSet.AsNoTracking()
            .Where(i => i.Resolution == ReconciliationResolution.Pending);

        if (reportId.HasValue)
            query = query.Where(i => i.ReportId == reportId.Value);

        return await query
            .OrderBy(i => i.CreatedAtUtc)
            .ToListAsync(ct);
    }

    public async Task<ReconciliationItem?> GetByPaymentIdAsync(
        Guid paymentId, CancellationToken ct = default)
    {
        return await DbSet
            .AsNoTracking()
            .FirstOrDefaultAsync(i => i.PaymentId == paymentId, ct);
    }

    public Task AddAsync(ReconciliationItem item, CancellationToken ct = default)
    {
        DbSet.Add(item);
        return Task.CompletedTask;
    }

    public async Task AddRangeAsync(IEnumerable<ReconciliationItem> items, CancellationToken ct = default)
    {
        await Context.AddRangeAsync(items, ct);
    }

    public Task UpdateAsync(ReconciliationItem item, byte[] rowVersion, CancellationToken ct = default)
    {
        SetOriginalRowVersion(item, rowVersion);
        DbSet.Update(item);
        return Task.CompletedTask;
    }
}
