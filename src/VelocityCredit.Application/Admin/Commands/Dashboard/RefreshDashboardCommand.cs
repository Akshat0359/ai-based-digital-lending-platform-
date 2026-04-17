using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Common.Interfaces;
using VelocityCredit.Contracts.Admin;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Admin.Commands.Dashboard;

/// <summary>
/// Invalidates the in-memory dashboard stats cache so the next
/// <c>GET /dashboard/stats</c> recomputes from source.
/// </summary>
public sealed record RefreshDashboardCommand()
    : IRequest<Result<DashboardRefreshResultDto>>, IAuditableAdminCommand
{
    /// <inheritdoc />
    public AdminAction AuditAction => AdminAction.DashboardSnapshotRefreshed;

    /// <inheritdoc />
    public string TargetEntityType => "DashboardSnapshot";

    /// <inheritdoc />
    public Guid TargetEntityId => Guid.Empty;

    /// <inheritdoc />
    public string? Reason => null;
}
