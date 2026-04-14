using MediatR;
using VelocityCredit.Application.Common;

namespace VelocityCredit.Application.AI.Commands.OverrideCreditAssessment;

/// <summary>
/// Command to override a credit assessment with an admin-supplied risk level and score.
/// Preserves the original assessment alongside the override.
/// </summary>
public record OverrideCreditAssessmentCommand(
    Guid AssessmentId,
    string OverrideReason,
    string AdjustedRiskLevel,
    int AdjustedVelocityScore
) : IRequest<Result>;
