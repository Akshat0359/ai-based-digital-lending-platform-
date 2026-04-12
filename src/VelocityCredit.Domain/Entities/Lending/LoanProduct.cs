using VelocityCredit.Domain.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Domain.Entities.Lending;

/// <summary>
/// Represents a loan product offered by Velocity Credit (e.g., Personal Loan, Business Loan).
/// Product terms are copied to the Loan entity at disbursement — changes here do NOT
/// retroactively affect existing loans.
/// </summary>
public class LoanProduct : BaseEntity
{
    // ── Identity ──────────────────────────────────────────────────────────────
    public string Name { get; set; } = string.Empty;
    /// <summary>Short unique code: PERSONAL / BUSINESS / EDUCATION / EMERGENCY.</summary>
    public string Code { get; set; } = string.Empty;
    public LoanProductType Type { get; set; }
    public string Description { get; set; } = string.Empty;

    // ── Pricing ───────────────────────────────────────────────────────────────
    /// <summary>Annual interest rate, e.g. 12.00 = 12%. Range: 0.01–36.00.</summary>
    public decimal InterestRatePerAnnum { get; set; }
    /// <summary>Processing fee as % of loan amount. Range: 0–10.</summary>
    public decimal ProcessingFeePercent { get; set; }

    // ── Amount & Tenure Bounds ────────────────────────────────────────────────
    public decimal MinAmount { get; set; }
    public decimal MaxAmount { get; set; }
    public int MinTenureMonths { get; set; }
    public int MaxTenureMonths { get; set; }

    // ── Eligibility Criteria ──────────────────────────────────────────────────
    public int? MinCibilScore { get; set; }
    public decimal? MinMonthlyIncome { get; set; }
    /// <summary>Maximum Debt-to-Income ratio allowed (0–1). Null = no DTI restriction.</summary>
    public decimal? MaxDebtToIncomeRatio { get; set; }
    public int MinAgeYears { get; set; } = 18;
    public int MaxAgeYears { get; set; } = 65;
    public string EligibilityCriteria { get; set; } = string.Empty;

    // ── Documents ─────────────────────────────────────────────────────────────
    /// <summary>
    /// JSON-serialized List&lt;DocumentType&gt;. Stored as a JSON string via EF Core value converter.
    /// Use <see cref="GetRequiredDocuments()"/> to deserialize.
    /// </summary>
    public string RequiredDocumentTypes { get; set; } = "[]";

    // ── Penalties & Grace Period ──────────────────────────────────────────────
    public decimal PrepaymentPenaltyPercent { get; set; } = 0m;
    public decimal LatePenaltyRatePerAnnum { get; set; } = 2.0m;
    public int GracePeriodDays { get; set; } = 0;

    // ── Status ────────────────────────────────────────────────────────────────
    /// <summary>
    /// When false, no new applications can be created against this product.
    /// Existing applications and loans are unaffected.
    /// </summary>
    public bool IsActive { get; set; } = true;

    // ── Domain Methods ────────────────────────────────────────────────────────

    /// <summary>
    /// Checks whether a borrower is eligible for this product.
    /// Returns (true, empty list) on success or (false, list of reasons) on failure.
    /// </summary>
    public (bool IsEligible, List<string> Reasons) IsEligible(Borrower borrower)
    {
        var reasons = new List<string>();

        // KYC must be verified
        if (!borrower.CanApplyForLoan())
            reasons.Add("KYC must be verified before applying.");

        // Age check (leap-safe)
        int age = borrower.GetAge();
        if (age < MinAgeYears)
            reasons.Add($"Applicant must be at least {MinAgeYears} years old.");
        if (age > MaxAgeYears)
            reasons.Add($"Applicant must be no older than {MaxAgeYears} years.");

        // CIBIL score
        if (MinCibilScore.HasValue && borrower.CibilScore.HasValue && borrower.CibilScore < MinCibilScore)
            reasons.Add($"CIBIL score {borrower.CibilScore} is below the minimum required {MinCibilScore}.");
        else if (MinCibilScore.HasValue && !borrower.CibilScore.HasValue)
            reasons.Add("CIBIL score is not available. Please contact support.");

        // Minimum monthly income
        if (MinMonthlyIncome.HasValue && borrower.MonthlyIncome < MinMonthlyIncome)
            reasons.Add($"Monthly income ₹{borrower.MonthlyIncome:N0} is below the minimum required ₹{MinMonthlyIncome:N0}.");

        // DTI check (we need a proposed EMI amount — caller must pass it; use 0 here as a pre-check)
        // Full DTI check happens in CheckProductEligibilityQuery with the actual proposed EMI.

        return (reasons.Count == 0, reasons);
    }

    /// <summary>
    /// Checks whether a given DTI ratio is within the allowed threshold for this product.
    /// DTI = (ExistingEmi + ProposedEmi) / MonthlyIncome
    /// </summary>
    public bool IsDtiAcceptable(decimal dtiRatio) =>
        !MaxDebtToIncomeRatio.HasValue || dtiRatio <= MaxDebtToIncomeRatio.Value;

    /// <summary>Returns true if the requested amount is within this product's bounds.</summary>
    public bool ValidateAmount(decimal amount) => amount >= MinAmount && amount <= MaxAmount;

    /// <summary>Returns true if the requested tenure is within this product's bounds.</summary>
    public bool ValidateTenure(int months) => months >= MinTenureMonths && months <= MaxTenureMonths;

    /// <summary>Deserializes the required document types from the JSON string column.</summary>
    public List<DocumentType> GetRequiredDocuments()
    {
        if (string.IsNullOrWhiteSpace(RequiredDocumentTypes) || RequiredDocumentTypes == "[]")
            return [];

        return System.Text.Json.JsonSerializer.Deserialize<List<DocumentType>>(RequiredDocumentTypes) ?? [];
    }
}
