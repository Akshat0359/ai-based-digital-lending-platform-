using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Common.Behaviors;
using VelocityCredit.Application.Common.Interfaces;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Admin.Commands.Reconciliation;

/// <summary>
/// Triggers generation of a reconciliation report for the specified date range.
/// </summary>
public sealed record RunReconciliationReportCommand(
    DateOnly PeriodStart,
    DateOnly PeriodEnd) : IRequest<Result<Guid>>, ITransactionalCommand, IAuditableAdminCommand
{
    /// <inheritdoc />
    public AdminAction AuditAction => AdminAction.ReconciliationReportGenerated;

    /// <inheritdoc />
    public string TargetEntityType => "ReconciliationReport";

    /// <inheritdoc />
    public Guid TargetEntityId => Guid.Empty;

    /// <inheritdoc />
    public string? Reason => null;
}
