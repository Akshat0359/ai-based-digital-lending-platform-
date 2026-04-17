namespace VelocityCredit.Application.Analytics;

/// <summary>
/// Expanded 30-category taxonomy shared between the GPT-based categorization
/// service (primary) and the keyword-based <see cref="TransactionCategorizationEngine"/>
/// (fallback). See <c>docs/gap-analysis/GAP_01_TRANSACTION_LOG_ANALYZER.md §2A.2</c>.
/// </summary>
public static class TransactionCategoryTaxonomy
{
    // ── Income categories (10) ────────────────────────────────────────────────
    public const string SalaryWages = "Salary / Wages";
    public const string FreelanceConsulting = "Freelance / Consulting";
    public const string BusinessIncome = "Business Income";
    public const string InterestIncome = "Interest Income";
    public const string DividendInvestmentReturns = "Dividend / Investment Returns";
    public const string RentalIncome = "Rental Income";
    public const string GovernmentBenefits = "Government Benefits";
    public const string RefundReversal = "Refund / Reversal";
    public const string GiftFamilySupport = "Gift / Family Support";
    public const string OtherIncome = "Other Income";

    // ── Expense categories (18) ───────────────────────────────────────────────
    public const string EmiLoanRepayment = "EMI / Loan Repayment";
    public const string CreditCardPayment = "Credit Card Payment";
    public const string RentLease = "Rent / Lease";
    public const string UtilitiesBills = "Utilities & Bills";
    public const string InsurancePremium = "Insurance Premium";
    public const string SipMutualFundInvestment = "SIP / Mutual Fund / Investment";
    public const string GroceriesEssentials = "Groceries & Essentials";
    public const string DiningFoodDelivery = "Dining & Food Delivery";
    public const string FuelTransportation = "Fuel & Transportation";
    public const string EducationLearning = "Education & Learning";
    public const string MedicalHealthcare = "Medical & Healthcare";
    public const string ShoppingRetail = "Shopping & Retail";
    public const string SubscriptionMemberships = "Subscription & Memberships";
    public const string TravelHolidays = "Travel & Holidays";
    public const string PersonalCareLifestyle = "Personal Care & Lifestyle";
    public const string CharityDonations = "Charity & Donations";
    public const string GovernmentTax = "Government & Tax";
    public const string AtmCashWithdrawal = "ATM / Cash Withdrawal";

    // ── Transfer / Uncategorized (2) ──────────────────────────────────────────
    public const string LegacyTransfer = "Transfer";
    public const string TransferInterAccount = "Transfer (Inter-Account)";
    public const string Uncategorized = "Uncategorized";

    /// <summary>All 10 income categories, in taxonomy order.</summary>
    public static readonly IReadOnlyList<string> IncomeCategories =
    [
        SalaryWages, FreelanceConsulting, BusinessIncome, InterestIncome,
        DividendInvestmentReturns, RentalIncome, GovernmentBenefits,
        RefundReversal, GiftFamilySupport, OtherIncome,
    ];

    /// <summary>All 18 expense categories, in taxonomy order.</summary>
    public static readonly IReadOnlyList<string> ExpenseCategories =
    [
        EmiLoanRepayment, CreditCardPayment, RentLease, UtilitiesBills,
        InsurancePremium, SipMutualFundInvestment, GroceriesEssentials,
        DiningFoodDelivery, FuelTransportation, EducationLearning,
        MedicalHealthcare, ShoppingRetail, SubscriptionMemberships,
        TravelHolidays, PersonalCareLifestyle, CharityDonations,
        GovernmentTax, AtmCashWithdrawal,
    ];

    /// <summary>Transfer / uncategorized bucket (2).</summary>
    public static readonly IReadOnlyList<string> TransferCategories =
    [
        TransferInterAccount, Uncategorized,
    ];

    /// <summary>All 30 categories, in taxonomy order.</summary>
    public static readonly IReadOnlyList<string> All =
        [.. IncomeCategories, .. ExpenseCategories, .. TransferCategories];

    /// <summary>
    /// Categories that are inherently recurring (monthly / periodic). These
    /// serve as strong signals to the recurrence detector — see GAP_01 §2A.3.
    /// </summary>
    public static readonly IReadOnlyCollection<string> InherentlyRecurringCategories =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            SalaryWages,
            EmiLoanRepayment,
            RentLease,
            InsurancePremium,
            SipMutualFundInvestment,
            SubscriptionMemberships,
            CreditCardPayment,
            UtilitiesBills,
            RentalIncome,
        };

    /// <summary>Returns <c>true</c> if the category is one of the 10 income categories.</summary>
    public static bool IsIncomeCategory(string category) =>
        IncomeCategories.Contains(category, StringComparer.OrdinalIgnoreCase);

    /// <summary>Returns <c>true</c> if the category is one of the 18 expense categories.</summary>
    public static bool IsExpenseCategory(string category) =>
        ExpenseCategories.Contains(category, StringComparer.OrdinalIgnoreCase);

    /// <summary>Returns <c>true</c> if the category is inherently recurring.</summary>
    public static bool IsInherentlyRecurring(string category) =>
        InherentlyRecurringCategories.Contains(category);
}
