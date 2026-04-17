using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.AI;

namespace VelocityCredit.Application.AI.Queries.GetCreditScore;

/// <summary>
/// Query to run AI credit scoring on a borrower for a specific loan product.
/// Persists a CreditAssessment entity and returns the result.
/// </summary>
public record GetCreditScoreQuery(
    Guid BorrowerId,
    Guid LoanProductId,
    Guid? LoanApplicationId,
    decimal LoanAmount,
    int TenureMonths,
    decimal ProposedEmi
) : IRequest<Result<CreditScoreResponseDto>>;
