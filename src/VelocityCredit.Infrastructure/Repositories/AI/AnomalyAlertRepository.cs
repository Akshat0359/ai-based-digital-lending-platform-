using VelocityCredit.Application.Abstractions.Repositories.AI;
using VelocityCredit.Domain.Entities.AI;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace VelocityCredit.Infrastructure.Repositories.AI;

public class AnomalyAlertRepository : BaseRepository<AnomalyAlert>, IAnomalyAlertRepository
{
    public AnomalyAlertRepository(ApplicationDbContext context) : base(context) { }

    public async Task<AnomalyAlert?> GetByIdAsync(
        Guid id, CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

    public async Task<List<AnomalyAlert>> GetByBorrowerIdAsync(
        Guid borrowerId, AlertStatus? statusFilter, int page, int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = DbSet.AsNoTracking()
            .Where(a => a.BorrowerId == borrowerId);

        if (statusFilter.HasValue)
            query = query.Where(a => a.Status == statusFilter.Value);

        return await query
            .OrderByDescending(a => a.DetectedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
    }

    public async Task<int> GetActiveCountByBorrowerIdAsync(
        Guid borrowerId, CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking()
            .CountAsync(a => a.BorrowerId == borrowerId && a.Status != AlertStatus.Dismissed,
                cancellationToken);

    public Task<AnomalyAlert> AddAsync(
        AnomalyAlert alert, CancellationToken cancellationToken = default)
    {
        DbSet.Add(alert);
        return Task.FromResult(alert);
    }

    public Task AddRangeAsync(
        IEnumerable<AnomalyAlert> alerts, CancellationToken cancellationToken = default)
    {
        DbSet.AddRange(alerts);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(AnomalyAlert alert, CancellationToken cancellationToken = default)
    {
        DbSet.Update(alert);
        return Task.CompletedTask;
    }
}
