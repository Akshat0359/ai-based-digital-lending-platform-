using VelocityCredit.Domain.ValueObjects;

namespace VelocityCredit.Infrastructure.AI.Mappers;

/// <summary>
/// Converts <see cref="FinancialHealthFeatures"/> to the float[13] vector
/// expected by the financial health ONNX model (Random Forest).
/// Applies outlier clipping and derived features to match the training notebook's
/// preprocessing pipeline (OutlierClipper + FeatureEngineer).
/// Feature order MUST match the notebook's feature_columns list exactly.
/// </summary>
public sealed class FinancialHealthFeatureMapper
{
    /// <summary>Number of features expected by the model.</summary>
    public const int FeatureCount = 13;

    /// <summary>
    /// Maps raw financial health features to a preprocessed float array
    /// matching the ONNX model's input schema.
    /// </summary>
    public float[] Map(FinancialHealthFeatures f)
    {
        // Step 1: Clip outliers (matching notebook OutlierClipper)
        var creditUtilization = Math.Clamp(f.CreditUtilization, 0f, 1.5f);
        var debtToIncome = Math.Clamp(f.DebtToIncomeRatio, 0f, 3.0f);
        var pastDue30 = Math.Clamp(f.PastDue30_59, 0, 20);
        var pastDue60 = Math.Clamp(f.PastDue60_89, 0, 20);
        var pastDue90 = Math.Clamp(f.PastDue90Plus, 0, 20);
        var monthlyIncome = Math.Max(f.MonthlyIncome, 0f);

        // Step 2: Derived features (matching notebook FeatureEngineer)
        var monthlyIncomeLog = MathF.Log(1 + monthlyIncome);
        var totalPastDue = pastDue30 + pastDue60 + pastDue90;
        var hasPastDue = totalPastDue > 0 ? 1f : 0f;

        // Step 3: Feature vector in EXACT order matching model
        return
        [
            creditUtilization,       // credit_utilization (clipped [0, 1.5])
            f.Age,                   // age
            debtToIncome,            // debt_to_income (clipped [0, 3.0])
            monthlyIncome,           // monthly_income (raw, clamped ≥ 0)
            f.OpenCreditLines,       // open_credit_lines
            f.RealEstateLoans,       // real_estate_loans
            f.Dependents,            // dependents
            pastDue30,               // past_due_30_59 (clipped [0, 20])
            pastDue60,               // past_due_60_89 (clipped [0, 20])
            pastDue90,               // past_due_90_plus (clipped [0, 20])
            monthlyIncomeLog,        // monthly_income_log (derived)
            totalPastDue,            // total_past_due (derived)
            hasPastDue               // has_past_due (derived)
        ];
    }
}
