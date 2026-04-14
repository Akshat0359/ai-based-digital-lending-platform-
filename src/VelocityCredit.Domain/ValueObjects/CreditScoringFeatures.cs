namespace VelocityCredit.Domain.ValueObjects;

/// <summary>
/// Input to the credit scoring model (14 features).
/// Must provide ALL raw data needed by the feature mapper to produce float[14].
/// </summary>
public record CreditScoringFeatures(
    // ── Income & Employment (maps to Borrower fields) ──
    decimal MonthlyIncome,           // INR, from Borrower.MonthlyIncome → log1p(income)
    int EmploymentTenureYears,       // Years at current employer → employment_stability band (0–4)
    decimal DtiRatio,                // (ExistingEmi + ProposedEmi) / MonthlyIncome → estimated_dti
    int Age,                         // Borrower age → age_band (0–4)
    bool HasExistingEmi,             // Any active EMIs → 1/0

    // ── Delinquency History (from CIBIL bureau report) ──
    int TimesPastDue30,              // 30-day DPD count
    int TimesPastDue60,              // 60-day DPD count
    int TimesDelinquent,             // Total delinquency count
    // Derived: total_delinquencies = sum(30 + 60 + delinquent)
    // Derived: has_delinquency = total_delinquencies > 0 ? 1 : 0

    // ── Trade Line Features (from CIBIL bureau report) ──
    int ActiveTradeLines,            // Tot_Active_TL → active_ratio
    int TotalTradeLines,             // Total_TL → denominator for active_ratio
    int UnsecuredTradeLines,         // Unsecured_TL → unsecured_ratio
    int SecuredTradeLines,           // Secured_TL → denominator for unsecured_ratio
    int CreditProductTypeCount,      // Count of non-zero TL types → credit_mix_count

    // ── Inquiry Activity ──
    int TotalEnquiries,              // tot_enq → log1p(enquiries)

    // ── Demographics (encoded) ──
    int EducationLevel,              // SSC=0, 12TH=1, GRADUATE=2, POST-GRAD=3, PROFESSIONAL=4
    int MaritalStatus,               // Single=0, Married=1
    int Gender                       // M=0, F=1
);
