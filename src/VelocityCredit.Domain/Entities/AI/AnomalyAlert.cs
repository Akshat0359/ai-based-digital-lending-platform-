using VelocityCredit.Domain.Common;
using VelocityCredit.Domain.Entities.Analytics;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Domain.Entities.AI;

/// <summary>
/// Alert generated when anomaly detection identifies suspicious transaction patterns.
/// Severity derived from AnomalyScore: &lt; -0.5 → High, &lt; 0.0 → Medium, else Low.
/// </summary>
public class AnomalyAlert : BaseEntity
{
    // ── Relationships ─────────────────────────────────────────────────────────
    public Guid BorrowerId { get; set; }
    public Guid? TransactionRecordId { get; set; }

    // ── Alert Details ─────────────────────────────────────────────────────────
    public AnomalyAlertType AlertType { get; set; }
    public AlertSeverity Severity { get; private set; }

    /// <summary>Lower = more anomalous (from Isolation Forest model).</summary>
    public float AnomalyScore { get; private set; }

    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;

    /// <summary>JSON dict: feature → contribution value (SHAP).</summary>
    public string ShapExplanation { get; set; } = "{}";

    // ── Status ────────────────────────────────────────────────────────────────
    public AlertStatus Status { get; set; } = AlertStatus.New;
    public DateTimeOffset? DismissedAt { get; set; }
    public string? DismissedByUserId { get; set; }
    public string? DismissalReason { get; set; }

    // ── Audit ─────────────────────────────────────────────────────────────────
    public DateTimeOffset DetectedAt { get; set; }
    public string ModelVersion { get; set; } = string.Empty;

    // ── Navigation Properties ─────────────────────────────────────────────────
    public Borrower? Borrower { get; set; }
    public TransactionRecord? TransactionRecord { get; set; }

    // ── Domain Methods ────────────────────────────────────────────────────────

    /// <summary>
    /// Sets the anomaly score and derives severity.
    /// Score &lt; -0.5 → High, &lt; 0.0 → Medium, else Low.
    /// </summary>
    public void SetAnomalyScore(float score, float highThreshold = -0.5f)
    {
        AnomalyScore = score;
        Severity = DeriveSeverity(score, highThreshold);
    }

    /// <summary>
    /// Dismisses the alert. Requires a reason (min 10 chars enforced by validator).
    /// </summary>
    public void Dismiss(string userId, string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        Status = AlertStatus.Dismissed;
        DismissedAt = DateTimeOffset.UtcNow;
        DismissedByUserId = userId;
        DismissalReason = reason;
    }

    /// <summary>Marks the alert as viewed.</summary>
    public void MarkViewed()
    {
        if (Status == AlertStatus.New)
            Status = AlertStatus.Viewed;
    }

    /// <summary>Derives severity from anomaly score.</summary>
    public static AlertSeverity DeriveSeverity(float score, float highThreshold = -0.5f)
    {
        if (score < highThreshold) return AlertSeverity.High;
        if (score < 0.0f) return AlertSeverity.Medium;
        return AlertSeverity.Low;
    }
}
