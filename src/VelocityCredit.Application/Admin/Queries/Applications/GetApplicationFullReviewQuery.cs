using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Admin;

namespace VelocityCredit.Application.Admin.Queries.Applications;

/// <summary>
/// Retrieves the full <see cref="ApplicationReviewDto"/> payload for a loan
/// application. Aggregates application, borrower, documents, status history,
/// credit assessment, and financial statement data.
/// </summary>
public sealed record GetApplicationFullReviewQuery(Guid ApplicationId)
    : IRequest<Result<ApplicationReviewDto>>;
