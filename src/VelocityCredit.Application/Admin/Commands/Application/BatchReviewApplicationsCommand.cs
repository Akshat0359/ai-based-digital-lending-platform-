using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Common.Behaviors;
using VelocityCredit.Contracts.Admin;

namespace VelocityCredit.Application.Admin.Commands.Application;

/// <summary>
/// The decision an admin can make on a loan application during batch review.
/// </summary>
public enum ApplicationDecision
{
    Approve = 0,
    Reject = 1,

    /// <summary>
    /// Approve the application with a set of conditions that must be satisfied
    /// before disbursement. The <c>Conditions</c> field on the batch item must
    /// be non-empty when this decision is used.
    /// </summary>
    ApproveWithConditions = 2,
}

/// <summary>
/// A single item within a batch review operation.
/// <paramref name="Conditions"/> is required only when <paramref name="Decision"/>
/// is <see cref="ApplicationDecision.ApproveWithConditions"/>; the handler
/// forwards it verbatim to <c>LoanApplication.Approve(..., conditions: ...)</c>.
/// </summary>
public sealed record BatchReviewItem(
    Guid ApplicationId,
    ApplicationDecision Decision,
    string? Reason,
    string? Notes,
    string? Conditions = null);

/// <summary>
/// Reviews multiple loan applications in a single transactional batch.
/// Returns a <see cref="BatchReviewResultDto"/> containing per-item outcomes
/// so callers can surface accurate success/failure counts and item-level
/// error messages to admins.
/// </summary>
public sealed record BatchReviewApplicationsCommand(
    List<BatchReviewItem> Items)
    : IRequest<Result<BatchReviewResultDto>>, ITransactionalCommand;
