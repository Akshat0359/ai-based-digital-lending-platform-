using VelocityCredit.Domain.Common;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Domain.Entities.AI;

/// <summary>
/// Stores the result of an AI credit scoring prediction for a specific loan application.
/// VelocityScore and RiskLevel are derived from DefaultProbability — never set independently.
/// </summary>
public class CreditAssessment : BaseEntity
{
    // ── Relationships ─────────────────────────────────────────────────────────
    public Guid BorrowerId { get; set; }
    public Guid? LoanApplicationId { get; set; }
    public Guid? LoanProductId { get; set; }

    // ── Scoring Inputs ────────────────────────────────────────────────────────
    public decimal RequestedAmount { get; set; }
    public int RequestedTenureMonths { get; set; }
    public decimal ProposedEmi { get; set; }

    // ── Model Output ──────────────────────────────────────────────────────────
    /// <summary>Probability of default, 0.0–1.0 (precision 18,6).</summary>
    public decimal DefaultProbability { get; private set; }

    /// <summary>0–1000, derived: (int)((1 - DefaultProbability) × 1000).</summary>
    public int VelocityScore { get; private set; }

    /// <summary>Derived from DefaultProbability using configurable thresholds.</summary>
    public RiskLevel RiskLevel { get; private set; }

    // ── Explanations ──────────────────────────────────────────────────────────
    /// <summary>JSON array of top risk factor descriptions.</summary>
    public string RiskFactors { get; set; } = "[]";

    /// <summary>JSON array of improvement suggestions.</summary>
    public string ImprovementSuggestions { get; set; } = "[]";

    /// <summary>JSON dict: feature_name → SHAP value. For audit trail only.</summary>
    public string FeatureImportance { get; set; } = "{}";

    /// <summary>Business-rule-derived approval probability, nullable.</summary>
    public decimal? ApprovalProbability { get; set; }

    // ── Model Metadata ────────────────────────────────────────────────────────
    public string ModelVersion { get; set; } = string.Empty;
    public string ModelName { get; set; } = string.Empty;

    // ── Audit ─────────────────────────────────────────────────────────────────
    public DateTimeOffset AssessedAt { get; set; }
    public bool AssessedBySystem { get; set; } = true;
    public Guid? OverriddenByAdminId { get; set; }
    public string? OverrideReason { get; set; }

    // ── Navigation Properties ─────────────────────────────────────────────────
    public Borrower? Borrower { get; set; }
    public LoanApplication? LoanApplication { get; set; }
    public LoanProduct? LoanProduct { get; set; }

    // ── Domain Methods ────────────────────────────────────────────────────────

    /// <summary>
    /// Sets scoring results derived from DefaultProbability.
    /// VelocityScore = (int)((1 - probability) × 1000).
    /// RiskLevel is derived from thresholds.
    /// </summary>
    public void SetScoringResult(
        decimal defaultProbability,
        decimal lowThreshold = 0.15m,
        decimal mediumThreshold = 0.35m,
        decimal highThreshold = 0.60m)
    {
        if (defaultProbability < 0 || defaultProbability > 1)
            throw new ArgumentOutOfRangeException(
                nameof(defaultProbability), "Must be between 0.0 and 1.0.");

        DefaultProbability = defaultProbability;
        VelocityScore = (int)((1m - defaultProbability) * 1000m);
        RiskLevel = DeriveRiskLevel(defaultProbability, lowThreshold, mediumThreshold, highThreshold);
    }

    /// <summary>
    /// Applies an admin override to the assessment.
    /// Both adminId and reason are required together.
    /// </summary>
    public void ApplyAdminOverride(Guid adminId, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Override reason is required.", nameof(reason));

        OverriddenByAdminId = adminId;
        OverrideReason = reason;
        AssessedBySystem = false;
    }

    /// <summary>Derives RiskLevel from DefaultProbability using configurable thresholds.</summary>
    public static RiskLevel DeriveRiskLevel(
        decimal probability,
        decimal lowThreshold = 0.15m,
        decimal mediumThreshold = 0.35m,
        decimal highThreshold = 0.60m)
    {
        if (probability < lowThreshold) return RiskLevel.Low;
        if (probability < mediumThreshold) return RiskLevel.Medium;
        if (probability < highThreshold) return RiskLevel.High;
        return RiskLevel.VeryHigh;
    }
}
