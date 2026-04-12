using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Contracts.Lending;

// ── DTOs ─────────────────────────────────────────────────────────────────────

/// <summary>Loan product summary for list views.</summary>
public sealed class LoanProductDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Code { get; init; } = string.Empty;
    public LoanProductType Type { get; init; }
    public string Description { get; init; } = string.Empty;

    public decimal InterestRatePerAnnum { get; init; }
    public decimal ProcessingFeePercent { get; init; }

    public decimal MinAmount { get; init; }
    public decimal MaxAmount { get; init; }
    public int MinTenureMonths { get; init; }
    public int MaxTenureMonths { get; init; }

    public int? MinCibilScore { get; init; }
    public decimal? MinMonthlyIncome { get; init; }
    public decimal? MaxDebtToIncomeRatio { get; init; }
    public int MinAgeYears { get; init; }
    public int MaxAgeYears { get; init; }

    public decimal PrepaymentPenaltyPercent { get; init; }
    public decimal LatePenaltyRatePerAnnum { get; init; }
    public int GracePeriodDays { get; init; }

    public List<DocumentType> RequiredDocuments { get; init; } = [];
    public bool IsActive { get; init; }

    public byte[] RowVersion { get; init; } = [];
}

/// <summary>Result of an eligibility check against a loan product.</summary>
public sealed class EligibilityResultDto
{
    public bool IsEligible { get; init; }
    public List<string> Reasons { get; init; } = [];
    public decimal DtiRatio { get; init; }
    public decimal ProposedEmi { get; init; }
}

/// <summary>EMI calculation result (also used by the public calculator endpoint).</summary>
public sealed class EmiCalculationDto
{
    public decimal PrincipalAmount { get; init; }
    public decimal InterestRatePerAnnum { get; init; }
    public int TenureMonths { get; init; }
    public decimal EmiAmount { get; init; }
    public decimal TotalInterest { get; init; }
    public decimal TotalPayable { get; init; }
}
