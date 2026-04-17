namespace VelocityCredit.Contracts.AI;

/// <summary>Request to get a credit score for a borrower.</summary>
public record GetCreditScoreRequest
{
    public Guid BorrowerId { get; init; }
    public Guid LoanProductId { get; init; }
    public Guid? LoanApplicationId { get; init; }
    public decimal LoanAmount { get; init; }
    public int TenureMonths { get; init; }
    public decimal ProposedEmi { get; init; }
}

/// <summary>Credit score assessment response.</summary>
public record CreditScoreResponseDto
{
    public Guid AssessmentId { get; init; }
    public int VelocityScore { get; init; }               // 0–1000
    public string RiskLevel { get; init; } = string.Empty; // "Low", "Medium", "High", "VeryHigh"
    public decimal DefaultProbability { get; init; }       // 0.0–1.0 (admin only)
    public List<string> RiskFactors { get; init; } = [];
    public List<string> ImprovementSuggestions { get; init; } = [];
    public decimal? ApprovalProbability { get; init; }
    public string ModelVersion { get; init; } = string.Empty;
    public DateTimeOffset AssessedAt { get; init; }
}

/// <summary>DTO for retrieving an existing credit assessment.</summary>
public record CreditAssessmentDto
{
    public Guid Id { get; init; }
    public Guid BorrowerId { get; init; }
    public Guid? LoanApplicationId { get; init; }
    public int VelocityScore { get; init; }
    public string RiskLevel { get; init; } = string.Empty;
    public decimal DefaultProbability { get; init; }
    public List<string> RiskFactors { get; init; } = [];
    public List<string> ImprovementSuggestions { get; init; } = [];
    public decimal? ApprovalProbability { get; init; }
    public string ModelVersion { get; init; } = string.Empty;
    public string ModelName { get; init; } = string.Empty;
    public DateTimeOffset AssessedAt { get; init; }
    public bool AssessedBySystem { get; init; }
}
