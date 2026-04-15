using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Common.Behaviors;

namespace VelocityCredit.Application.Admin.Commands.Application;

/// <summary>
/// The decision an admin can make on a loan application during batch review.
/// </summary>
public enum ApplicationDecision
{
    Approve = 0,
    Reject = 1,
}

/// <summary>
/// A single item within a batch review operation.
/// </summary>
public sealed record BatchReviewItem(
    Guid ApplicationId,
    ApplicationDecision Decision,
    string? Reason,
    string? Notes);

/// <summary>
/// Reviews multiple loan applications in a single transactional batch.
/// </summary>
public sealed record BatchReviewApplicationsCommand(
    List<BatchReviewItem> Items) : IRequest<Result<Guid>>, ITransactionalCommand;
