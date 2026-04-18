using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Common.Behaviors;
using VelocityCredit.Application.Common.Interfaces;
using VelocityCredit.Contracts.Admin;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Admin.Commands.Reconciliation;

/// <summary>
/// Resolves a single reconciliation line item with the specified resolution.
/// Returns the authoritative persisted state so callers do not have to
/// re-derive fields like <c>MatchStatus</c> / <c>ResolvedBy</c> / <c>ResolvedAt</c>
/// from the request.
/// </summary>
public sealed record ResolveReconciliationItemCommand(
    Guid ItemId,
    ReconciliationResolution Resolution,
    string? Notes) : IRequest<Result<ResolveReconciliationItemResultDto>>, ITransactionalCommand, IAuditableAdminCommand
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
