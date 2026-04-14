using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.AI;

namespace VelocityCredit.Application.AI.Queries.GetFinancialHealth;

/// <summary>
/// Query to get financial health assessment for a borrower.
/// Returns cached assessment if less than 7 days old.
/// </summary>
public record GetFinancialHealthQuery(
    Guid BorrowerId
) : IRequest<Result<FinancialHealthResponseDto>>;
