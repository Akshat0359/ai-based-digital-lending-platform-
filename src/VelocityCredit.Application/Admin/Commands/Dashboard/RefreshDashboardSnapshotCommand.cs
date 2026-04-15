using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Common.Interfaces;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Admin.Commands.Dashboard;

/// <summary>
/// Regenerates the admin dashboard snapshot for the given date (defaults to today).
/// </summary>
public sealed record RefreshDashboardSnapshotCommand(
    DateOnly? Date) : IRequest<Result<Guid>>, IAuditableAdminCommand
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
