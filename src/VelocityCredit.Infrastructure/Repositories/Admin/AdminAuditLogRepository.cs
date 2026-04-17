using VelocityCredit.Application.Abstractions.Repositories.Admin;
using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace VelocityCredit.Infrastructure.Repositories.Admin;

/// <summary>
/// Repository for immutable admin audit log entries.
/// Does NOT extend BaseRepository because AdminAuditLog extends AuditLogEntity (no RowVersion).
/// Supports Add and Read operations only — no Update or Delete (append-only).
/// </summary>
public class AdminAuditLogRepository : IAdminAuditLogRepository
{
    private readonly ApplicationDbContext _context;
    private readonly DbSet<AdminAuditLog> _dbSet;

    public AdminAuditLogRepository(ApplicationDbContext context)
    {
        _context = context;
        _dbSet = context.Set<AdminAuditLog>();
    }

    public Task AddAsync(AdminAuditLog auditLog, CancellationToken ct = default)
    {
        _dbSet.Add(auditLog);
        return Task.CompletedTask;
    }

    public async Task<(IEnumerable<AdminAuditLog> Items, int TotalCount)> GetPagedAsync(
        Guid? adminUserId,
        AdminAction? action,
        string? targetEntityType,
        DateTimeOffset? dateFrom,
        DateTimeOffset? dateTo,
        Guid? correlationId,
        bool? isSuccess,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default,
        Guid? targetEntityId = null,
        IReadOnlyCollection<AdminAction>? actions = null)
    {
        var query = _dbSet.AsNoTracking().AsQueryable();

        if (adminUserId.HasValue)
            query = query.Where(a => a.AdminUserId == adminUserId.Value);
        if (action.HasValue)
            query = query.Where(a => a.Action == action.Value);
        if (actions is { Count: > 0 })
        {
            var actionSet = actions.Distinct().ToArray();
            query = query.Where(a => actionSet.Contains(a.Action));
        }
        if (!string.IsNullOrWhiteSpace(targetEntityType))
            query = query.Where(a => a.TargetEntityType == targetEntityType);
        if (targetEntityId.HasValue)
            query = query.Where(a => a.TargetEntityId == targetEntityId.Value);
        if (dateFrom.HasValue)
            query = query.Where(a => a.CreatedAtUtc >= dateFrom.Value.UtcDateTime);
        if (dateTo.HasValue)
            query = query.Where(a => a.CreatedAtUtc <= dateTo.Value.UtcDateTime);
        if (correlationId.HasValue)
            query = query.Where(a => a.CorrelationId == correlationId.Value);
        if (isSuccess.HasValue)
            query = query.Where(a => a.IsSuccess == isSuccess.Value);

        var totalCount = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(a => a.CreatedAtUtc)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<IReadOnlyList<AdminAuditLog>> GetByCorrelationIdAsync(
        Guid correlationId, CancellationToken ct = default)
    {
        return await _dbSet
            .AsNoTracking()
            .Where(a => a.CorrelationId == correlationId)
            .OrderBy(a => a.CreatedAtUtc)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<AdminAuditLog>> GetByDateRangeAsync(
        DateTimeOffset from,
        DateTimeOffset to,
        Guid? adminUserId,
        AdminAction? action,
        string? targetEntityType,
        CancellationToken ct = default)
    {
        var query = _dbSet
            .AsNoTracking()
            .Where(a => a.CreatedAtUtc >= from.UtcDateTime && a.CreatedAtUtc <= to.UtcDateTime);

        if (adminUserId.HasValue)
            query = query.Where(a => a.AdminUserId == adminUserId.Value);
        if (action.HasValue)
            query = query.Where(a => a.Action == action.Value);
        if (!string.IsNullOrWhiteSpace(targetEntityType))
            query = query.Where(a => a.TargetEntityType == targetEntityType);

        return await query
            .OrderByDescending(a => a.CreatedAtUtc)
            .ToListAsync(ct);
    }

    public async Task<long> GetCountAsync(CancellationToken ct = default)
    {
        return await _dbSet.AsNoTracking().LongCountAsync(ct);
    }
}
