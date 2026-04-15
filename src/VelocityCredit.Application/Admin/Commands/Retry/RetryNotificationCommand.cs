using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Common.Interfaces;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Admin.Commands.Retry;

/// <summary>
/// Retries sending a failed notification.
/// </summary>
public sealed record RetryNotificationCommand(
    Guid NotificationId,
    string Reason) : IRequest<Result<Guid>>, IAuditableAdminCommand
{
    /// <inheritdoc />
    public AdminAction AuditAction => AdminAction.NotificationRetried;

    /// <inheritdoc />
    public string TargetEntityType => "Notification";

    /// <inheritdoc />
    public Guid TargetEntityId => NotificationId;

    /// <inheritdoc />
    string? IAuditableAdminCommand.Reason => Reason;
}
