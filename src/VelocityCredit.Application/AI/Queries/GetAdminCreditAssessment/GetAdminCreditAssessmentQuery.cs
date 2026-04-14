using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.AI;

namespace VelocityCredit.Application.AI.Queries.GetAdminCreditAssessment;

/// <summary>
/// Query to get a specific credit assessment by ID with full admin details (including DefaultProbability + SHAP).
/// </summary>
public record GetAdminCreditAssessmentQuery(
    Guid AssessmentId
) : IRequest<Result<CreditAssessmentDto?>>;
