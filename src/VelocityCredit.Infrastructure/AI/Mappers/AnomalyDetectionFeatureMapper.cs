using VelocityCredit.Domain.ValueObjects;

namespace VelocityCredit.Infrastructure.AI.Mappers;

/// <summary>
/// Converts <see cref="TransactionFeatures"/> to the float[16] vector
/// expected by the anomaly detection ONNX model (XGBoost with IF score).
/// Uses Option A: iso_score = 0 (no separate Isolation Forest model).
/// Feature order MUST match the training notebook exactly.
/// </summary>
public sealed class AnomalyDetectionFeatureMapper
{
    /// <summary>Number of features expected by the model.</summary>
    public const int FeatureCount = 16;

    /// <summary>
    /// Maps application-level transaction features to a float array matching the ONNX input schema.
    /// Unavailable features (from IEEE-CIS training) are set to 0.
    /// </summary>
    public float[] Map(TransactionFeatures f)
    {
        return
        [
            MathF.Log(1 + (float)f.Amount),       // amount_log
            f.AmountZScore > 2.0f ? 1f : 0f,      // is_high_amount
            (float)f.Amount % 100 == 0 ? 1f : 0f, // is_round_amount
            f.Hour,                                 // hour (0–23)
            f.DayOfWeek,                            // day_of_week (0–6)
            f.IsNight ? 1f : 0f,                   // is_night
            MapChannel(f.ChannelEncoded),           // product_encoded
            0f,                                     // card_brand_encoded (not available)
            DeriveCardType(f.ChannelEncoded),       // card_type_encoded
            0f,                                     // email_domain_encoded (not applicable)
            0f,                                     // device_type_encoded (not available)
            0f,                                     // match_m4_encoded (not available)
            1f,                                     // addr_count (default: 1 address)
            f.TransactionCount24h,                  // card_txn_count
            f.DaysSinceFirstTransaction,            // days_since_first
            0f                                      // iso_score (Option A: default 0)
        ];
    }

    /// <summary>
    /// Maps application channel codes to IEEE-CIS product codes.
    /// UPI→0, NEFT→1, IMPS→2, RTGS→3, Card→4 (matching training encoder).
    /// </summary>
    internal static float MapChannel(int channelEncoded) => channelEncoded switch
    {
        0 => 0f, // UPI → C (0)
        1 => 1f, // NEFT → H (1)
        2 => 2f, // IMPS → R (2)
        3 => 3f, // RTGS → S (3)
        4 => 4f, // Card → W (4)
        _ => 0f
    };

    /// <summary>
    /// Derives card type from channel: Card channels → credit(2), others → debit(3).
    /// </summary>
    internal static float DeriveCardType(int channelEncoded) =>
        channelEncoded == 4 ? 2f : 3f;
}
