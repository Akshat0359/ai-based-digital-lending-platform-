namespace VelocityCredit.Domain.ValueObjects;

/// <summary>
/// Input to the financial health model (10 raw features + 3 derived by mapper = 13 total).
/// Provides raw data; FeatureMapper applies clipping, log transforms, and derived features.
/// </summary>
public record FinancialHealthFeatures(
    float CreditUtilization,       // 0–1.5 (revolving utilization) → clipped in mapper
    int Age,                        // Borrower age
    float DebtToIncomeRatio,        // 0–3.0 → clipped in mapper
    float MonthlyIncome,            // Raw monthly income (₹) → used for imputation AND log transform
    int OpenCreditLines,            // Active credit accounts
    int RealEstateLoans,            // Property loans
    int Dependents,                 // Financial dependents
    int PastDue30_59,               // 30–59 day DPD count → clipped [0, 20]
    int PastDue60_89,               // 60–89 day DPD count → clipped [0, 20]
    int PastDue90Plus               // 90+ day DPD count → clipped [0, 20]
    // Derived by mapper: MonthlyIncomeLog = log1p(MonthlyIncome)
    // Derived by mapper: TotalPastDue = PastDue30_59 + PastDue60_89 + PastDue90Plus
    // Derived by mapper: HasPastDue = TotalPastDue > 0 ? 1 : 0
);
