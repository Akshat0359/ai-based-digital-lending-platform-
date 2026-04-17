using VelocityCredit.Application.Abstractions.AI;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.ValueObjects;

namespace VelocityCredit.Application.AI.Services;

/// <summary>
/// Derives human-readable risk factors and improvement suggestions from the
/// raw model outputs (<see cref="CreditScoringFeatures"/> +
/// <see cref="CreditScoreResult.FeatureImportance"/>) and the requested
/// loan product. Centralises the translation so that every consumer of a
/// <c>CreditAssessment</c> sees the same wording.
/// See <c>docs/gap-analysis/GAP_03_AI_INTEGRATION_MODELS.md §2.5</c>.
/// </summary>
public interface IRiskFactorDeriver
{
    /// <summary>
    /// Returns a tuple of (risk factors, improvement suggestions).
    /// Both lists are always non-null. Risk factors are ordered by severity
    /// (most impactful first) and capped at five items.
    /// </summary>
    (IReadOnlyList<string> RiskFactors, IReadOnlyList<string> Suggestions) Derive(
        Borrower borrower,
        LoanProduct product,
        CreditScoringFeatures features,
        CreditScoreResult scoreResult,
        decimal proposedEmi);
}
