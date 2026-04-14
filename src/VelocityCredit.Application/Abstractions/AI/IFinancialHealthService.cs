using VelocityCredit.Domain.ValueObjects;

namespace VelocityCredit.Application.Abstractions.AI;

/// <summary>
/// Classifies borrower financial health using the ONNX financial health model.
/// </summary>
public interface IFinancialHealthService
{
    /// <summary>
    /// Classify a borrower's financial health based on credit bureau data.
    /// Returns health category, score, and recommendations.
    /// </summary>
    Task<FinancialHealthResult> ClassifyHealthAsync(
        FinancialHealthFeatures features,
        CancellationToken cancellationToken = default);
}

/// <summary>Result from financial health classification.</summary>
public record FinancialHealthResult(
    string Category,                 // "Healthy", "AtRisk", "Critical"
    int HealthScore,                 // 0–100
    float DelinquencyProbability,    // Raw P(delinquent) from ONNX [0.0–1.0]
    List<string> Recommendations     // Actionable insights
);
