namespace VelocityCredit.Application.Abstractions.AI;

/// <summary>
/// Generates loan product recommendations using the ONNX recommendation model.
/// </summary>
public interface ILoanRecommendationService
{
    /// <summary>
    /// Generate loan product recommendations based on borrower profile.
    /// Returns per-product probabilities sorted by likelihood.
    /// </summary>
    Task<LoanRecommendationResult> RecommendAsync(
        LoanRecommendationFeatures features,
        CancellationToken cancellationToken = default);
}

/// <summary>Input features for the loan recommendation model.</summary>
public record LoanRecommendationFeatures(
    float CibilNormalized,      // CibilScore / 900
    float LogIncome,            // log1p(MonthlyIncome)
    float DtiRatio,             // 0–1
    int EmploymentType,         // 0–5
    float LoanToIncome,         // RequestedAmount / (MonthlyIncome × 12)
    float InterestRate,         // Product interest rate (10–24%)
    float GradeEncoded,         // Credit grade proxy (0–6)
    int HasExistingDebt         // 0 or 1
);

/// <summary>Result from the loan recommendation model.</summary>
public record LoanRecommendationResult(
    List<ProductRecommendation> Recommendations
);

/// <summary>A single product recommendation.</summary>
public record ProductRecommendation(
    int ProductType,           // 0=Personal, 1=Business, 2=Education, 3=Emergency
    float Probability,         // Model's class probability
    string ProductName         // Human-readable name
);
