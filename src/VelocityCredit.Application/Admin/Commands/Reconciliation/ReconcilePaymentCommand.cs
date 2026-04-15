using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Common.Behaviors;
using VelocityCredit.Application.Common.Interfaces;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Admin.Commands.Reconciliation;

/// <summary>
/// Manually reconciles a payment with the specified status.
/// </summary>
public sealed record ReconcilePaymentCommand(
    Guid PaymentId,
    ReconciliationStatus Status,
    string? Notes) : IRequest<Result<Guid>>, ITransactionalCommand, IAuditableAdminCommand
{
    /// <inheritdoc />
    public AdminAction AuditAction => AdminAction.PaymentReconciled;

    /// <inheritdoc />
    public string TargetEntityType => "Payment";

    /// <inheritdoc />
    public Guid TargetEntityId => PaymentId;

    /// <inheritdoc />
    public string? Reason => Notes;
}
