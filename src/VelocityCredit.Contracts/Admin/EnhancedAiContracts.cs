namespace VelocityCredit.Contracts.Admin;

/// <summary>
/// AI operations dashboard with model metrics, prediction volume, and alerts.
/// </summary>
public record AiDashboardDto
{
    /// <summary>Metrics for each deployed AI model.</summary>
    public List<AiModelMetricsDto> Models { get; init; } = [];

    /// <summary>Prediction volume statistics.</summary>
    public AiPredictionVolumeDto PredictionVolume { get; init; } = null!;

    /// <summary>Active alerts related to AI model performance.</summary>
    public List<AiAlertDto> Alerts { get; init; } = [];

    /// <summary>Timestamp when this dashboard data was generated.</summary>
    public DateTime GeneratedAt { get; init; }
}

/// <summary>
/// Performance and operational metrics for a single AI model.
/// </summary>
public record AiModelMetricsDto
{
    /// <summary>Name of the model (e.g., "CreditScoring-v2").</summary>
    public string ModelName { get; init; } = null!;

    /// <summary>Version identifier of the model.</summary>
    public string ModelVersion { get; init; } = null!;

    /// <summary>Current operational status (e.g., "Active", "Degraded").</summary>
    public string Status { get; init; } = null!;

    /// <summary>Timestamp when the model was last retrained.</summary>
    public DateTime LastRetrainedAt { get; init; }

    /// <summary>Timestamp of the next scheduled retrain, if any.</summary>
    public DateTime? NextScheduledRetrain { get; init; }

    /// <summary>Area Under the ROC Curve metric.</summary>
    public decimal Auc { get; init; }

    /// <summary>Precision metric (positive predictive value).</summary>
    public decimal Precision { get; init; }

    /// <summary>Recall metric (sensitivity).</summary>
    public decimal Recall { get; init; }

    /// <summary>F1 score (harmonic mean of precision and recall).</summary>
    public decimal F1Score { get; init; }

    /// <summary>Decision threshold for the model.</summary>
    public decimal Threshold { get; init; }

    /// <summary>Number of predictions made in the last 24 hours.</summary>
    public int PredictionsLast24h { get; init; }

    /// <summary>Number of predictions made in the last 7 days.</summary>
    public int PredictionsLast7d { get; init; }

    /// <summary>Number of predictions made in the last 30 days.</summary>
    public int PredictionsLast30d { get; init; }
}

/// <summary>
/// Aggregated prediction volume statistics.
/// </summary>
public record AiPredictionVolumeDto
{
    /// <summary>Total predictions in the last 24 hours.</summary>
    public int Last24Hours { get; init; }

    /// <summary>Total predictions in the last 7 days.</summary>
    public int Last7Days { get; init; }

    /// <summary>Total predictions in the last 30 days.</summary>
    public int Last30Days { get; init; }
}

/// <summary>
/// Severity level for AI model alerts.
/// </summary>
public enum AiAlertSeverity
{
    /// <summary>Low severity — informational notice.</summary>
    Low,

    /// <summary>Medium severity — warrants monitoring.</summary>
    Medium,

    /// <summary>High severity — action recommended.</summary>
    High,

    /// <summary>Critical severity — immediate action required.</summary>
    Critical
}

/// <summary>
/// Alert related to AI model performance or operational issues.
/// </summary>
public record AiAlertDto
{
    /// <summary>Alert identifier.</summary>
    public Guid Id { get; init; }

    /// <summary>Name of the model that triggered the alert.</summary>
    public string ModelName { get; init; } = null!;

    /// <summary>Severity level of the alert.</summary>
    public AiAlertSeverity Severity { get; init; }

    /// <summary>Human-readable alert message.</summary>
    public string Message { get; init; } = null!;

    /// <summary>Timestamp when the alert was detected.</summary>
    public DateTime DetectedAt { get; init; }

    /// <summary>Whether the alert has been acknowledged by an admin.</summary>
    public bool IsAcknowledged { get; init; }
}
