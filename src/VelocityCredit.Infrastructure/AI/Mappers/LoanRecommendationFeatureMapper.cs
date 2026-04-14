using VelocityCredit.Application.Abstractions.AI;

namespace VelocityCredit.Infrastructure.AI.Mappers;

/// <summary>
/// Converts <see cref="LoanRecommendationFeatures"/> to the float[8] vector
/// expected by the loan recommendation ONNX model (XGBoost multi-class).
/// Feature order MUST match the training notebook exactly.
/// </summary>
public sealed class LoanRecommendationFeatureMapper
{
    /// <summary>Number of features expected by the model.</summary>
    public const int FeatureCount = 8;

    /// <summary>
    /// Maps loan recommendation features to a float array matching the ONNX model's input schema.
    /// </summary>
    public float[] Map(LoanRecommendationFeatures f)
    {
        return
        [
            f.CibilNormalized,      // cibil_normalized (CibilScore / 900)
            f.LogIncome,            // log_income (log1p(MonthlyIncome))
            f.DtiRatio,             // dti_india (0–1)
            f.EmploymentType,       // employment_type (0–5)
            f.LoanToIncome,         // loan_to_income
            f.InterestRate,         // int_rate_india (10–24%)
            f.GradeEncoded,         // grade_encoded (CIBIL band → 0–6)
            f.HasExistingDebt       // has_existing_debt (0 or 1)
        ];
    }

    /// <summary>
    /// Maps CIBIL score to Lending Club-equivalent grade (A=6 … G=0).
    /// </summary>
    public static float EncodeCibilGrade(int cibilScore) => cibilScore switch
    {
        >= 850 => 6f, // A
        >= 750 => 5f, // B
        >= 700 => 4f, // C
        >= 650 => 3f, // D
        >= 550 => 2f, // E
        >= 400 => 1f, // F
        _ => 0f       // G
    };
}
