using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Common.Behaviors;
using VelocityCredit.Application.Common.Interfaces;
using VelocityCredit.Contracts.Admin;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Admin.Commands.Application;

/// <summary>
/// Asks the applicant for additional information or documents. Emits a
/// notification and keeps the application in <c>UnderReview</c> (or transitions
/// <c>Submitted</c> → <c>UnderReview</c>) while the applicant responds.
/// </summary>
public sealed record RequestInfoCommand(
    Guid ApplicationId,
    IReadOnlyList<string> RequestedDocumentTypes,
    string? Message,
    int ResponseDeadlineDays)
    : IRequest<Result<RequestInfoResultDto>>, ITransactionalCommand, IAuditableAdminCommand
{
    /// <inheritdoc />
    public AdminAction AuditAction => AdminAction.ApplicationRequestedMoreInfo;

    /// <inheritdoc />
    public string TargetEntityType => "LoanApplication";

    /// <inheritdoc />
    public Guid TargetEntityId => ApplicationId;

    /// <inheritdoc />
    public string? Reason => Message;
}
