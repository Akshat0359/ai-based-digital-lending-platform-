using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.AI;

namespace VelocityCredit.Application.AI.Queries.GetLoanRecommendations;

/// <summary>
/// Query to get AI-generated loan recommendations for a borrower.
/// Returns cached recommendations if still valid (&lt; 24 hours old).
/// </summary>
public record GetLoanRecommendationsQuery(
    Guid BorrowerId
) : IRequest<Result<LoanRecommendationResponseDto>>;
