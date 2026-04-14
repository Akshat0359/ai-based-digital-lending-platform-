using VelocityCredit.Domain.ValueObjects;

namespace VelocityCredit.Application.Abstractions.AI;

/// <summary>
/// Predicts the probability of loan default using the ONNX credit scoring model.
/// </summary>
public interface ICreditScoringService
{
    /// <summary>
    /// Predict the probability of loan default for a borrower.
    /// Returns default probability, risk category, and feature importance.
    /// </summary>
    Task<CreditScoreResult> PredictDefaultProbabilityAsync(
        CreditScoringFeatures features,
        CancellationToken cancellationToken = default);
}

/// <summary>Result from the credit scoring model.</summary>
public record CreditScoreResult(
    decimal DefaultProbability,                    // 0.0–1.0
    string RiskCategory,                           // "Low", "Medium", "High", "VeryHigh"
    Dictionary<string, float> FeatureImportance    // SHAP values
);
