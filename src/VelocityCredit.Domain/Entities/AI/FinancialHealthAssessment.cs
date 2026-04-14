using VelocityCredit.Domain.Common;
using VelocityCredit.Domain.Entities.Analytics;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Domain.Entities.AI;

/// <summary>
/// Financial health assessment based on ML model output.
/// HealthScore and HealthCategory are derived from DefaultProbability.
/// </summary>
public class FinancialHealthAssessment : BaseEntity
{
    // ── Relationships ─────────────────────────────────────────────────────────
    public Guid BorrowerId { get; set; }
    public Guid? FinancialStatementId { get; set; }

    // ── Model Output ──────────────────────────────────────────────────────────
    /// <summary>Derived from DefaultProbability using configurable thresholds.</summary>
    public HealthCategory HealthCategory { get; private set; }

    /// <summary>0–100, computed as (int)((1 - DefaultProbability) × 100).</summary>
    public int HealthScore { get; private set; }

    /// <summary>Calibrated P(delinquent) from ONNX model, 0.0–1.0.</summary>
    public decimal DefaultProbability { get; private set; }

    // ── Explanations ──────────────────────────────────────────────────────────
    /// <summary>JSON array of actionable recommendation strings.</summary>
    public string Recommendations { get; set; } = "[]";

    /// <summary>JSON array of feature-contribution pairs.</summary>
    public string TopRiskFactors { get; set; } = "[]";

    /// <summary>JSON dict: feature_name → SHAP value.</summary>
    public string ShapValues { get; set; } = "{}";

    // ── Model Metadata ────────────────────────────────────────────────────────
    public string ModelVersion { get; set; } = string.Empty;

    /// <summary>JSON: {HealthyMax: 0.10, AtRiskMax: 0.50} — for audit trail.</summary>
    public string ThresholdsUsed { get; set; } = "{}";

    // ── Audit ─────────────────────────────────────────────────────────────────
    public DateTimeOffset AssessedAt { get; set; }

    // ── Navigation Properties ─────────────────────────────────────────────────
    public Borrower? Borrower { get; set; }
    public FinancialStatement? FinancialStatement { get; set; }

    // ── Domain Methods ────────────────────────────────────────────────────────

    /// <summary>
    /// Sets the health assessment results derived from DefaultProbability.
    /// HealthScore = (int)((1 - probability) × 100).
    /// HealthCategory derived via configurable thresholds.
    /// </summary>
    public void SetHealthResult(
        decimal defaultProbability,
        decimal healthyThreshold = 0.10m,
        decimal atRiskThreshold = 0.50m)
    {
        if (defaultProbability < 0 || defaultProbability > 1)
            throw new ArgumentOutOfRangeException(
                nameof(defaultProbability), "Must be between 0.0 and 1.0.");

        DefaultProbability = defaultProbability;
        HealthScore = (int)((1m - defaultProbability) * 100m);
        HealthCategory = DeriveHealthCategory(defaultProbability, healthyThreshold, atRiskThreshold);
    }

    /// <summary>Derives HealthCategory from DefaultProbability.</summary>
    public static HealthCategory DeriveHealthCategory(
        decimal probability,
        decimal healthyThreshold = 0.10m,
        decimal atRiskThreshold = 0.50m)
    {
        if (probability < healthyThreshold) return HealthCategory.Healthy;
        if (probability < atRiskThreshold) return HealthCategory.AtRisk;
        return HealthCategory.Critical;
    }
}
