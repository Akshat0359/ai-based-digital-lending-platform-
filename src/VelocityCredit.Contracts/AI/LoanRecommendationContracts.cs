namespace VelocityCredit.Contracts.AI;

/// <summary>Loan recommendation response.</summary>
public record LoanRecommendationResponseDto
{
    public Guid BorrowerId { get; init; }
    public List<RecommendationItemDto> Recommendations { get; init; } = [];
    public DateTimeOffset GeneratedAt { get; init; }
    public DateTimeOffset ExpiresAt { get; init; }
}

/// <summary>A single loan product recommendation.</summary>
public record RecommendationItemDto
{
    public Guid LoanProductId { get; init; }
    public string ProductCode { get; init; } = string.Empty;
    public string ProductName { get; init; } = string.Empty;
    public decimal Probability { get; init; }
    public bool IsEligible { get; init; }
    public string? IneligibilityReason { get; init; }
    public string Reasoning { get; init; } = string.Empty;
    public decimal MinAmount { get; init; }
    public decimal MaxAmount { get; init; }
    public string InterestRateRange { get; init; } = string.Empty;
}
