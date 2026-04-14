using VelocityCredit.Domain.ValueObjects;

namespace VelocityCredit.Infrastructure.AI.Mappers;

/// <summary>
/// Converts <see cref="CreditScoringFeatures"/> to the float[14] vector
/// expected by the credit scoring ONNX model (LightGBM).
/// Feature order MUST match the training notebook exactly.
/// </summary>
public sealed class CreditScoringFeatureMapper
{
    /// <summary>Number of features expected by the model.</summary>
    public const int FeatureCount = 14;

    /// <summary>
    /// Maps raw borrower features to a float array matching the ONNX model's input schema.
    /// </summary>
    public float[] Map(CreditScoringFeatures f)
    {
        var totalDelinquencies = f.TimesPastDue30 + f.TimesPastDue60 + f.TimesDelinquent;

        return
        [
            MathF.Log(1 + (float)f.MonthlyIncome),                          // log_monthly_income
            CategorizeEmploymentStability(f.EmploymentTenureYears),           // employment_stability
            (float)f.DtiRatio,                                               // estimated_dti
            CategorizeAge(f.Age),                                            // age_band
            f.HasExistingEmi ? 1f : 0f,                                     // has_existing_emi
            totalDelinquencies,                                              // total_delinquencies
            totalDelinquencies > 0 ? 1f : 0f,                               // has_delinquency
            f.ActiveTradeLines / (float)(f.TotalTradeLines + 1),            // active_ratio
            f.UnsecuredTradeLines /
                (float)(f.UnsecuredTradeLines + f.SecuredTradeLines + 1),    // unsecured_ratio
            f.CreditProductTypeCount,                                        // credit_mix_count
            MathF.Log(1 + f.TotalEnquiries),                                // log_total_inquiries
            f.EducationLevel,                                                // education_encoded (0–4)
            f.MaritalStatus,                                                 // marital_encoded (0–1)
            f.Gender                                                         // gender_encoded (0–1)
        ];
    }

    /// <summary>
    /// Maps employment tenure to stability band (matching notebook encoding).
    /// 0 = &lt;1 yr, 1 = 1-3 yr, 2 = 3-5 yr, 3 = 5-10 yr, 4 = 10+ yr.
    /// </summary>
    internal static float CategorizeEmploymentStability(int years) => years switch
    {
        < 1 => 0f,
        < 3 => 1f,
        < 5 => 2f,
        < 10 => 3f,
        _ => 4f
    };

    /// <summary>
    /// Maps age to band (matching notebook encoding).
    /// 0 = &lt;25, 1 = 25-35, 2 = 35-45, 3 = 45-55, 4 = 55+.
    /// </summary>
    internal static float CategorizeAge(int age) => age switch
    {
        < 25 => 0f,
        < 35 => 1f,
        < 45 => 2f,
        < 55 => 3f,
        _ => 4f
    };
}
