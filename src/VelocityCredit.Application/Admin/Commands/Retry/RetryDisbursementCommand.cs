using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Common.Behaviors;
using VelocityCredit.Application.Common.Interfaces;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Admin.Commands.Retry;

/// <summary>
/// Retries a failed disbursement transfer via the payment gateway.
/// </summary>
public sealed record RetryDisbursementCommand(
    Guid DisbursementTransferId,
    string Reason) : IRequest<Result<Guid>>, ITransactionalCommand, IAuditableAdminCommand
{
    /// <inheritdoc />
    public AdminAction AuditAction => AdminAction.DisbursementRetried;

    /// <inheritdoc />
    public string TargetEntityType => "DisbursementTransfer";

    /// <inheritdoc />
    public Guid TargetEntityId => DisbursementTransferId;

    /// <inheritdoc />
    string? IAuditableAdminCommand.Reason => Reason;
}
