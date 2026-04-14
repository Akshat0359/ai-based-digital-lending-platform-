using MediatR;
using VelocityCredit.Application.Common;

namespace VelocityCredit.Application.AI.Commands.OverrideCreditAssessment;

/// <summary>
/// Command to record an administrative override for a credit assessment.
/// Records the admin identity and override reason via ApplyAdminOverride.
/// VelocityScore and RiskLevel are always derived from DefaultProbability
/// and cannot be set directly.
/// </summary>
public record OverrideCreditAssessmentCommand(
    Guid AssessmentId,
    string OverrideReason
) : IRequest<Result>;
