using VelocityCredit.Domain.ValueObjects;

namespace VelocityCredit.Application.Abstractions.AI;

/// <summary>
/// Detects spending anomalies in transaction data using the ONNX Isolation Forest model.
/// </summary>
public interface IAnomalyDetectionService
{
    /// <summary>
    /// Detect spending anomalies in a borrower's recent transactions.
    /// Returns anomaly scores and explanations for each transaction.
    /// </summary>
    Task<AnomalyDetectionResult> DetectAnomaliesAsync(
        List<TransactionFeatures> transactions,
        CancellationToken cancellationToken = default);
}

/// <summary>Result from anomaly detection.</summary>
public record AnomalyDetectionResult(
    List<TransactionAnomaly> Anomalies,
    int TotalTransactionsAnalyzed,
    float AnomalyRate               // Percentage of anomalous transactions
);

/// <summary>Anomaly detection result for a single transaction.</summary>
public record TransactionAnomaly(
    int TransactionIndex,
    float AnomalyScore,             // Lower = more anomalous
    bool IsAnomaly,                 // score < threshold
    string Reason                   // Human-readable SHAP explanation
);
