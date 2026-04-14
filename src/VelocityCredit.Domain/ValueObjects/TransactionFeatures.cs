namespace VelocityCredit.Domain.ValueObjects;

/// <summary>
/// Input to the anomaly detection model.
/// Provides application-level transaction data; FeatureMapper converts to float[16].
/// </summary>
public record TransactionFeatures(
    decimal Amount,
    float AmountZScore,              // Z-score relative to borrower's average
    int Hour,                        // 0–23
    int DayOfWeek,                   // 0–6
    bool IsNight,                    // hour >= 22 OR hour <= 5
    int TransactionCount24h,         // # transactions in last 24 hours
    int ChannelEncoded,              // Payment channel as int (UPI=0, NEFT=1, IMPS=2, RTGS=3, Card=4)
    int DaysSinceFirstTransaction    // Days since borrower's first transaction
);
