using MediatR;
using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Admin.Queries.AuditLog;

/// <summary>
/// Retrieves a filtered, paged view of admin audit-log entries.
/// </summary>
/// <param name="Page">1-based page number.</param>
/// <param name="PageSize">Items per page (1-100).</param>
/// <param name="AdminUserId">Optional admin actor filter.</param>
/// <param name="Action">Optional action filter (<see cref="AdminAction"/> name, case-insensitive).</param>
/// <param name="EntityType">Optional target-entity-type filter.</param>
/// <param name="EntityId">Optional target-entity-id filter.</param>
/// <param name="From">Optional inclusive lower bound.</param>
/// <param name="To">Optional inclusive upper bound.</param>
/// <param name="Severity">Optional severity bucket filter.</param>
public sealed record GetAdminAuditLogsQuery(
    int Page,
    int PageSize,
    Guid? AdminUserId,
    string? Action,
    string? EntityType,
    Guid? EntityId,
    DateTime? From,
    DateTime? To,
    AuditSeverity? Severity) : IRequest<PagedResult<AdminAuditLogDto>>;
