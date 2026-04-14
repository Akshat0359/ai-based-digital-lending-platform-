using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.AI;
using VelocityCredit.Contracts.Common;

namespace VelocityCredit.Application.AI.Queries.GetAllCreditAssessments;

/// <summary>
/// Query to get a paginated list of all credit assessments (admin).
/// </summary>
public record GetAllCreditAssessmentsQuery(
    int Page = 1,
    int PageSize = 20
) : IRequest<Result<PagedResult<CreditAssessmentDto>>>;
