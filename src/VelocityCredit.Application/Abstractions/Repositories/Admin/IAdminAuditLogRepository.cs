using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Abstractions.Repositories.Admin;

/// <summary>
/// Repository for immutable admin audit log entries.
/// Supports Add and Read operations only — no Update or Delete (append-only).
/// </summary>
public interface IAdminAuditLogRepository
{
    /// <summary>Adds a new audit log entry.</summary>
    Task AddAsync(AdminAuditLog auditLog, CancellationToken ct = default);

    /// <summary>Gets paged audit log entries with optional filters.</summary>
    /// <remarks>
    /// <paramref name="targetEntityId"/> filters to entries for a single target
    /// entity. <paramref name="actions"/> filters to any of the supplied admin
    /// actions — when combined with <paramref name="action"/> the intersection
    /// is applied, which the audit-log query uses to honour an
    /// <c>AuditSeverity</c> filter (severity is derived from action, so the
    /// caller expands it to the matching action set).
    /// </remarks>
    Task<(IEnumerable<AdminAuditLog> Items, int TotalCount)> GetPagedAsync(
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
        IReadOnlyCollection<AdminAction>? actions = null);

    /// <summary>Gets all entries sharing a correlation ID (batch operations).</summary>
    Task<IReadOnlyList<AdminAuditLog>> GetByCorrelationIdAsync(
        Guid correlationId, CancellationToken ct = default);

    /// <summary>Gets entries in a date range with optional filters (for export).</summary>
    Task<IReadOnlyList<AdminAuditLog>> GetByDateRangeAsync(
        DateTimeOffset from,
        DateTimeOffset to,
        Guid? adminUserId,
        AdminAction? action,
        string? targetEntityType,
        CancellationToken ct = default);

    /// <summary>Gets the total count of audit log entries.</summary>
    Task<long> GetCountAsync(CancellationToken ct = default);
}
