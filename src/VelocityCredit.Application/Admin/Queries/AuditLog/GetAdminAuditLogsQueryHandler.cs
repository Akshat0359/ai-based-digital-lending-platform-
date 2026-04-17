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
            ct: cancellationToken);

        var materialised = items.ToList();

        // Additional in-memory filters the repository does not know about.
        if (request.EntityId.HasValue)
        {
            materialised = materialised.Where(l => l.TargetEntityId == request.EntityId.Value).ToList();
        }

        if (request.Severity.HasValue)
        {
            materialised = materialised.Where(l => MapSeverity(l.Action) == request.Severity.Value).ToList();
        }

        var adminIds = materialised.Select(l => l.AdminUserId).Distinct().ToList();
        var users = new Dictionary<Guid, ApplicationUser>();
        foreach (var id in adminIds)
        {
            var user = await _unitOfWork.Users.GetByIdAsync(id, cancellationToken);
            if (user is not null)
            {
                users[id] = user;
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
            Severity = MapSeverity(entry.Action),
            OldValue = entry.PreviousState,
            NewValue = entry.NewState,
            IpAddress = entry.IpAddress,
            UserAgent = entry.UserAgent,
            Notes = entry.Notes ?? entry.Reason,
        };
    }

    internal static AuditSeverity MapSeverity(AdminAction action) => action switch
    {
        AdminAction.ApplicationRejected => AuditSeverity.Critical,
        AdminAction.ApplicationBatchRejected => AuditSeverity.Critical,
        AdminAction.KycRejected => AuditSeverity.Critical,
        AdminAction.DocumentRejected => AuditSeverity.Warning,
        AdminAction.LoanDisbursed => AuditSeverity.Critical,
        AdminAction.DisbursementRetried => AuditSeverity.Warning,
        AdminAction.RefundInitiated => AuditSeverity.Critical,
        AdminAction.CreditScoreOverridden => AuditSeverity.Critical,
        AdminAction.UserDisabled => AuditSeverity.Critical,
        AdminAction.RoleAssigned => AuditSeverity.Critical,
        AdminAction.RoleRemoved => AuditSeverity.Critical,
        AdminAction.PermissionAssigned => AuditSeverity.Critical,
        AdminAction.PermissionRemoved => AuditSeverity.Critical,
        AdminAction.ApplicationBatchApproved => AuditSeverity.Warning,
        AdminAction.NotificationRetried => AuditSeverity.Info,
        AdminAction.AnomalyDetectionTriggered => AuditSeverity.Warning,
        _ => AuditSeverity.Info,
    };
}
