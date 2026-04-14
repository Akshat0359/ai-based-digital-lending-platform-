namespace VelocityCredit.Contracts.AI;

/// <summary>Anomaly detection response.</summary>
public record AnomalyDetectionResponseDto
{
    public Guid BorrowerId { get; init; }
    public int TotalTransactionsAnalyzed { get; init; }
    public int AnomaliesDetected { get; init; }
    public float AnomalyRate { get; init; }
    public List<AnomalyAlertDto> Alerts { get; init; } = [];
}

/// <summary>A single anomaly alert.</summary>
public record AnomalyAlertDto
{
    public Guid Id { get; init; }
    public string AlertType { get; init; } = string.Empty;
    public string Severity { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public float AnomalyScore { get; init; }
    public Guid? TransactionRecordId { get; init; }
    public DateTimeOffset? TransactionDate { get; init; }
    public decimal? TransactionAmount { get; init; }
    public string Status { get; init; } = string.Empty;
    public DateTimeOffset DetectedAt { get; init; }
}

/// <summary>Request to dismiss an anomaly alert.</summary>
public record DismissAnomalyAlertRequest
{
    public string DismissalReason { get; init; } = string.Empty;
}
