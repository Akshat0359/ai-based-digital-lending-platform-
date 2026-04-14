namespace VelocityCredit.Domain.Enums;

/// <summary>Severity of an anomaly alert derived from anomaly score.</summary>
public enum AlertSeverity
{
    Low = 0,       // AnomalyScore >= 0.0 (borderline)
    Medium = 1,    // AnomalyScore < 0.0 (notable)
    High = 2       // AnomalyScore < -0.5 (significant)
}
