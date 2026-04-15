using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Common.Behaviors;
using VelocityCredit.Application.Common.Interfaces;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Admin.Commands.Reconciliation;

/// <summary>
/// Resolves a single reconciliation line item with the specified resolution.
/// </summary>
public sealed record ResolveReconciliationItemCommand(
    Guid ItemId,
    ReconciliationResolution Resolution,
    string? Notes) : IRequest<Result<Guid>>, ITransactionalCommand, IAuditableAdminCommand
{
    /// <inheritdoc />
    public AdminAction AuditAction => AdminAction.ReconciliationItemResolved;

    /// <inheritdoc />
    public string TargetEntityType => "ReconciliationItem";

    /// <inheritdoc />
    public Guid TargetEntityId => ItemId;

    /// <inheritdoc />
    public string? Reason => Notes;
}
