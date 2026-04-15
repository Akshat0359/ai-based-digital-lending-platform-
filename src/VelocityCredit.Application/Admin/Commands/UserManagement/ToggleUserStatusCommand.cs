using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Common.Interfaces;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Admin.Commands.UserManagement;

/// <summary>
/// Enables or disables a user account.
/// </summary>
public sealed record ToggleUserStatusCommand(
    Guid UserId,
    bool IsActive,
    string Reason) : IRequest<Result<Guid>>, IAuditableAdminCommand
{
    /// <inheritdoc />
    public AdminAction AuditAction => IsActive
        ? AdminAction.UserEnabled
        : AdminAction.UserDisabled;

    /// <inheritdoc />
    public string TargetEntityType => "ApplicationUser";

    /// <inheritdoc />
    public Guid TargetEntityId => UserId;

    /// <inheritdoc />
    string? IAuditableAdminCommand.Reason => Reason;
}
