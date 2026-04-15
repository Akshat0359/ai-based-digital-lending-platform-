using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Common.Interfaces;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Admin.Commands.Application;

/// <summary>
/// Assigns a loan application to a specific reviewer admin user.
/// </summary>
public sealed record AssignApplicationToReviewerCommand(
    Guid ApplicationId,
    Guid ReviewerAdminUserId) : IRequest<Result<Guid>>, IAuditableAdminCommand
{
    /// <inheritdoc />
    public AdminAction AuditAction => AdminAction.ApplicationAssignedToReviewer;

    /// <inheritdoc />
    public string TargetEntityType => "LoanApplication";

    /// <inheritdoc />
    public Guid TargetEntityId => ApplicationId;

    /// <inheritdoc />
    public string? Reason => null;
}
