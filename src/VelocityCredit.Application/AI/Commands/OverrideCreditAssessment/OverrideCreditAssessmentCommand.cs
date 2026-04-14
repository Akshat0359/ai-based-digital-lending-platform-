using MediatR;
using VelocityCredit.Application.Common;

namespace VelocityCredit.Application.AI.Commands.OverrideCreditAssessment;

/// <summary>
/// Command to override a credit assessment with an admin-supplied reason.
/// <para>
/// Note: <paramref name="AdjustedRiskLevel"/> and <paramref name="AdjustedVelocityScore"/>
/// are recorded in the request but NOT directly applied to the entity because
/// VelocityScore and RiskLevel are derived from DefaultProbability.
/// The domain model would need to be extended to support direct overrides.
/// Currently, only the admin identity and reason are recorded via ApplyAdminOverride.
/// </para>
/// </summary>
public record OverrideCreditAssessmentCommand(
    Guid AssessmentId,
    string OverrideReason,
    string AdjustedRiskLevel,
    int AdjustedVelocityScore
) : IRequest<Result>;
