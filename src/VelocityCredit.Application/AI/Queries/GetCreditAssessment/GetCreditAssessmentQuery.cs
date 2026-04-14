using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.AI;

namespace VelocityCredit.Application.AI.Queries.GetCreditAssessment;

/// <summary>
/// Query to retrieve the most recent CreditAssessment for a borrower or loan application.
/// Returns null result if none exists (not an error).
/// </summary>
public record GetCreditAssessmentQuery(
    Guid? BorrowerId,
    Guid? LoanApplicationId
) : IRequest<Result<CreditAssessmentDto?>>;
