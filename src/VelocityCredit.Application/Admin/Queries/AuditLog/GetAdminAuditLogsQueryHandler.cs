using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.Entities.Identity;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Admin.Queries.AuditLog;

/// <summary>
/// Handler for <see cref="GetAdminAuditLogsQuery"/>. Defers filtering to the
/// repository when possible and hydrates admin display fields from the user
/// repository in a single batch lookup.
/// </summary>
public sealed class GetAdminAuditLogsQueryHandler
    : IRequestHandler<GetAdminAuditLogsQuery, PagedResult<AdminAuditLogDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<GetAdminAuditLogsQueryHandler> _logger;

    public GetAdminAuditLogsQueryHandler(
        IUnitOfWork unitOfWork,
        ILogger<GetAdminAuditLogsQueryHandler> logger)
    {
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<PagedResult<AdminAuditLogDto>> Handle(
        GetAdminAuditLogsQuery request, CancellationToken cancellationToken)
    {
        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);

        AdminAction? actionFilter = null;
        if (!string.IsNullOrWhiteSpace(request.Action)
            && Enum.TryParse<AdminAction>(request.Action, ignoreCase: true, out var parsed))
        {
            actionFilter = parsed;
        }

        DateTimeOffset? fromOffset = request.From.HasValue
            ? new DateTimeOffset(DateTime.SpecifyKind(request.From.Value, DateTimeKind.Utc))
            : null;
        DateTimeOffset? toOffset = request.To.HasValue
            ? new DateTimeOffset(DateTime.SpecifyKind(request.To.Value, DateTimeKind.Utc))
            : null;

        // Severity is derived from Action, so we expand it to the matching
        // action set and hand the expansion to the repository. This keeps
        // filtering + paging consistent (previously the handler filtered
        // post-page, producing a TotalCount that did not match Items and
        // dropping matches on other pages).
        IReadOnlyCollection<AdminAction>? severityActions = null;
        if (request.Severity.HasValue)
        {
            severityActions = AdminActionCatalogue.ActionsForSeverity(request.Severity.Value);
            if (severityActions.Count == 0)
            {
                // No action maps to this severity → empty page.
                return PagedResult<AdminAuditLogDto>.Create(
                    Array.Empty<AdminAuditLogDto>(), page, pageSize, 0);
            }
        }

        var (items, totalCount) = await _unitOfWork.AdminAuditLogs.GetPagedAsync(
            adminUserId: request.AdminUserId,
            action: actionFilter,
            targetEntityType: request.EntityType,
            dateFrom: fromOffset,
            dateTo: toOffset,
            correlationId: null,
            isSuccess: null,
            pageNumber: page,
            pageSize: pageSize,
            ct: cancellationToken,
            targetEntityId: request.EntityId,
            actions: severityActions);

        var materialised = items.ToList();

        var adminIds = materialised.Select(l => l.AdminUserId).Distinct().ToList();
        var users = new Dictionary<Guid, ApplicationUser>();
        if (adminIds.Count > 0)
        {
            // Single batch lookup avoids the N+1 round-trip per audit page.
            var loaded = await _unitOfWork.Users.GetByIdsAsync(adminIds, cancellationToken);
            foreach (var user in loaded)
            {
                users[user.Id] = user;
            }
        }

        var dtos = materialised.Select(l => ToDto(l, users)).ToList();

        _logger.LogDebug("Returning {Count} audit-log entries (page {Page}/{Size})",
            dtos.Count, page, pageSize);

        return PagedResult<AdminAuditLogDto>.Create(dtos, page, pageSize, totalCount);
    }

    internal static AdminAuditLogDto ToDto(
        AdminAuditLog entry, IReadOnlyDictionary<Guid, ApplicationUser> users)
    {
        users.TryGetValue(entry.AdminUserId, out var user);

        return new AdminAuditLogDto
        {
            Id = entry.Id,
            Timestamp = entry.CreatedAtUtc,
            AdminUserId = entry.AdminUserId.ToString(),
            AdminUserName = string.IsNullOrWhiteSpace(entry.AdminUserName)
                ? user?.UserName ?? string.Empty
                : entry.AdminUserName,
            AdminEmail = user?.Email ?? string.Empty,
            Action = entry.Action.ToString(),
            EntityType = entry.TargetEntityType,
            EntityId = entry.TargetEntityId == Guid.Empty ? null : entry.TargetEntityId,
            Severity = AdminActionCatalogue.SeverityOf(entry.Action),
            OldValue = entry.PreviousState,
            NewValue = entry.NewState,
            IpAddress = entry.IpAddress,
            UserAgent = entry.UserAgent,
            Notes = entry.Notes ?? entry.Reason,
        };
    }

    internal static AuditSeverity MapSeverity(AdminAction action)
        => AdminActionCatalogue.SeverityOf(action);
}
