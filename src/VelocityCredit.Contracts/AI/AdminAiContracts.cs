namespace VelocityCredit.Contracts.AI;

/// <summary>Dashboard response for the admin AI overview.</summary>
public record AiDashboardResponseDto
{
    public List<ModelStatusDto> Models { get; init; } = [];
    public ChatbotUsageDto ChatbotUsage { get; init; } = new();
    public AlertSummaryDto RecentAlerts { get; init; } = new();
}

/// <summary>Status and metrics for a single ML model.</summary>
public record ModelStatusDto
{
    public string Name { get; init; } = string.Empty;
    public string Version { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public DateTimeOffset? LastUsed { get; init; }
    public long TotalPredictions { get; init; }
    public double AverageInferenceMs { get; init; }
    public Dictionary<string, double> ReportedMetrics { get; init; } = new();
}

/// <summary>Chatbot usage statistics for admin.</summary>
public record ChatbotUsageDto
{
    public long TotalConversations { get; init; }
    public long TotalMessages { get; init; }
    public decimal EstimatedMonthlyCost { get; init; }
    public List<ToolUsageDto> MostUsedTools { get; init; } = [];
}

/// <summary>A tool usage count.</summary>
public record ToolUsageDto
{
    public string Tool { get; init; } = string.Empty;
    public int Count { get; init; }
}

/// <summary>Anomaly alert summary counts.</summary>
public record AlertSummaryDto
{
    public int TotalActiveAlerts { get; init; }
    public int HighSeverity { get; init; }
    public int MediumSeverity { get; init; }
    public int LowSeverity { get; init; }
}

/// <summary>Request to override a credit assessment.</summary>
public record OverrideCreditAssessmentRequest
{
    public string OverrideReason { get; init; } = string.Empty;
    public string AdjustedRiskLevel { get; init; } = string.Empty;
    public int AdjustedVelocityScore { get; init; }
}

/// <summary>Request to trigger anomaly detection for a borrower.</summary>
public record TriggerAnomalyDetectionRequest
{
    public Guid BorrowerId { get; init; }
    public Guid? TransactionLogId { get; init; }
}
