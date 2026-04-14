namespace VelocityCredit.Contracts.AI;

/// <summary>Financial health assessment response.</summary>
public record FinancialHealthResponseDto
{
    public Guid BorrowerId { get; init; }
    public string HealthCategory { get; init; } = string.Empty;
    public int HealthScore { get; init; }                      // 0–100
    public float DelinquencyProbability { get; init; }         // 0.0–1.0
    public List<string> Recommendations { get; init; } = [];
    public List<RiskFactorDto> TopRiskFactors { get; init; } = [];
    public decimal? SavingsRate { get; init; }
    public decimal? DtiRatio { get; init; }
    public DateTimeOffset AssessedAt { get; init; }
    public string ModelVersion { get; init; } = string.Empty;
    public ThresholdsDto ThresholdsUsed { get; init; } = new();
}

/// <summary>Thresholds used for health category derivation.</summary>
public record ThresholdsDto
{
    public float HealthyMax { get; init; } = 0.10f;
    public float AtRiskMax { get; init; } = 0.50f;
}

/// <summary>A risk factor with SHAP contribution.</summary>
public record RiskFactorDto
{
    public string Feature { get; init; } = string.Empty;
    public float Contribution { get; init; }
    public string Description { get; init; } = string.Empty;
}
