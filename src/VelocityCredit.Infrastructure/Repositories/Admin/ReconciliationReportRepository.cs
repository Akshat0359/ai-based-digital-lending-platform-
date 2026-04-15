using VelocityCredit.Application.Abstractions.Repositories.Admin;
using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace VelocityCredit.Infrastructure.Repositories.Admin;

/// <summary>Repository for reconciliation report management.</summary>
public class ReconciliationReportRepository : BaseRepository<ReconciliationReport>, IReconciliationReportRepository
{
    public ReconciliationReportRepository(ApplicationDbContext context) : base(context) { }

    public async Task<ReconciliationReport?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        await DbSet.FirstOrDefaultAsync(r => r.Id == id, ct);

    public async Task<ReconciliationReport?> GetByIdWithItemsAsync(
        Guid id, int itemPage, int itemPageSize, CancellationToken ct = default)
    {
        if (itemPage < 1) itemPage = 1;
        if (itemPageSize < 1) itemPageSize = 10;

        var report = await DbSet.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id, ct);
        if (report is null)
            return null;

        var items = await Context.Set<ReconciliationItem>()
            .AsNoTracking()
            .Where(i => i.ReportId == id)
            .OrderBy(i => i.CreatedAtUtc)
            .Skip((itemPage - 1) * itemPageSize)
            .Take(itemPageSize)
            .ToListAsync(ct);

        // Populate the navigation property on the detached entity for caller convenience
        foreach (var item in items)
        {
            report.Items.Add(item);
        }

        return report;
    }

    public async Task<(IEnumerable<ReconciliationReport> Items, int TotalCount)> GetPagedAsync(
        ReconciliationReportStatus? status,
        DateOnly? dateFrom,
        DateOnly? dateTo,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default)
    {
        if (pageNumber < 1) pageNumber = 1;
        if (pageSize < 1) pageSize = 10;

        var query = DbSet.AsNoTracking().AsQueryable();

        if (status.HasValue)
            query = query.Where(r => r.Status == status.Value);
        if (dateFrom.HasValue)
            query = query.Where(r => r.PeriodStart >= dateFrom.Value);
        if (dateTo.HasValue)
            query = query.Where(r => r.PeriodEnd <= dateTo.Value);

        var totalCount = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(r => r.CreatedAtUtc)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<ReconciliationReport?> GetLatestByStatusAsync(
        ReconciliationReportStatus status, CancellationToken ct = default)
    {
        return await DbSet
            .AsNoTracking()
            .Where(r => r.Status == status)
            .OrderByDescending(r => r.CreatedAtUtc)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<IReadOnlyList<ReconciliationReport>> GetByDateRangeAsync(
        DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        return await DbSet
            .AsNoTracking()
            .Where(r => r.PeriodStart >= from && r.PeriodEnd <= to)
            .OrderByDescending(r => r.CreatedAtUtc)
            .ToListAsync(ct);
    }

    public Task AddAsync(ReconciliationReport report, CancellationToken ct = default)
    {
        DbSet.Add(report);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(ReconciliationReport report, byte[] rowVersion, CancellationToken ct = default)
    {
        SetOriginalRowVersion(report, rowVersion);
        DbSet.Update(report);
        return Task.CompletedTask;
    }
}
