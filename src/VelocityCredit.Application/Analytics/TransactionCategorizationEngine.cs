using System.Globalization;

namespace VelocityCredit.Application.Analytics;

/// <summary>
/// Keyword-based transaction categorization engine for Indian banking patterns.
/// <para>
/// <b>Role:</b> Offline fallback for the primary GPT-based categorization
/// service (<c>ITransactionCategorizationAiService</c>). When the OpenAI API
/// is unavailable — missing API key, network failure, timeout, malformed
/// response — the upload pipeline delegates here. See
/// <c>docs/gap-analysis/GAP_01_TRANSACTION_LOG_ANALYZER.md §2A</c> and §3.5.
/// </para>
/// <para>
/// Covers the same 30-category taxonomy (<see cref="TransactionCategoryTaxonomy"/>)
/// used by the GPT service so fallback results slot into the same downstream
/// pipeline without schema changes.
/// </para>
/// Registered as a singleton in DI (stateless, rules are immutable).
/// </summary>
public class TransactionCategorizationEngine
{
    /// <summary>
    /// Directionality of a rule: some keywords are income-only (e.g., SALARY),
    /// some are expense-only (e.g., RENT), and some are ambiguous and the
    /// <c>isCredit</c> flag disambiguates them (e.g., INTEREST, INSURANCE, FD).
    /// </summary>
    private enum Direction
    {
        IncomeOnly,
        ExpenseOnly,
        Either,
    }

    // Rules are evaluated in order; the first match wins. Order matters —
    // specific patterns must be listed before more generic ones.
    private static readonly IReadOnlyList<CategoryRule> Rules =
    [
        // ── Income-direction rules ────────────────────────────────────────────
        new(TransactionCategoryTaxonomy.SalaryWages,
            ["salary", "payroll", "ctc", "stipend", "wages"],
            Direction.IncomeOnly, IsRecurring: true),

        new(TransactionCategoryTaxonomy.FreelanceConsulting,
            ["freelance", "consulting", "professional fee", "invoice"],
            Direction.IncomeOnly, IsRecurring: false),

        new(TransactionCategoryTaxonomy.BusinessIncome,
            ["business credit", "trade receipt", "gst refund", "sales revenue"],
            Direction.IncomeOnly, IsRecurring: false),

        new(TransactionCategoryTaxonomy.DividendInvestmentReturns,
            ["dividend", "mutual fund redemption", "stock sale", "capital gains"],
            Direction.IncomeOnly, IsRecurring: false),

        new(TransactionCategoryTaxonomy.RentalIncome,
            ["rent received", "tenant", "lease income", "property income"],
            Direction.IncomeOnly, IsRecurring: true),

        new(TransactionCategoryTaxonomy.GovernmentBenefits,
            ["subsidy", "pension", "provident fund", "pf withdrawal", "pmjdy"],
            Direction.IncomeOnly, IsRecurring: true),

        new(TransactionCategoryTaxonomy.RefundReversal,
            ["refund", "reversal", "cashback", "chargeback"],
            Direction.IncomeOnly, IsRecurring: false),

        new(TransactionCategoryTaxonomy.GiftFamilySupport,
            ["gift", "family transfer", "remittance received"],
            Direction.IncomeOnly, IsRecurring: false),

        // ── Expense-direction rules ──────────────────────────────────────────
        new(TransactionCategoryTaxonomy.EmiLoanRepayment,
            [" emi", "loan repay", "instalment", "installment", "home loan", "car loan", "personal loan"],
            Direction.ExpenseOnly, IsRecurring: true),

        new(TransactionCategoryTaxonomy.CreditCardPayment,
            ["credit card", "cc payment", "card bill", "amex", "visa"],
            Direction.ExpenseOnly, IsRecurring: true),

        new(TransactionCategoryTaxonomy.RentLease,
            ["rent", "housing", "pg ", "hostel", "landlord", "lease"],
            Direction.ExpenseOnly, IsRecurring: true),

        new(TransactionCategoryTaxonomy.UtilitiesBills,
            ["electricity", "water bill", "broadband", "gas bill", "mobile recharge",
             "jio", "airtel", "bsnl", "wifi"],
            Direction.ExpenseOnly, IsRecurring: true),

        new(TransactionCategoryTaxonomy.SipMutualFundInvestment,
            ["sip", "mutual fund", "systematic investment", "equity purchase", "stock purchase",
             "fd booking", "rd booking"],
            Direction.ExpenseOnly, IsRecurring: true),

        new(TransactionCategoryTaxonomy.GroceriesEssentials,
            ["bigbasket", "blinkit", "grocer", "dmart", "jiomart"],
            Direction.ExpenseOnly, IsRecurring: false),

        new(TransactionCategoryTaxonomy.DiningFoodDelivery,
            ["swiggy", "zomato", "restaurant", "cafe", "café", "dine out", "food order"],
            Direction.ExpenseOnly, IsRecurring: false),

        new(TransactionCategoryTaxonomy.FuelTransportation,
            ["petrol", "diesel", "fuel", "hp ", "bpcl", "iocl", "ola", "uber", "cab", "metro", "toll"],
            Direction.ExpenseOnly, IsRecurring: false),

        new(TransactionCategoryTaxonomy.EducationLearning,
            ["school", "college", "university", "tuition", "coursera", "udemy", "coaching", "exam fee"],
            Direction.ExpenseOnly, IsRecurring: false),

        new(TransactionCategoryTaxonomy.MedicalHealthcare,
            ["hospital", "pharmacy", "medical", "apollo", "doctor", "diagnostic", "lab test"],
            Direction.ExpenseOnly, IsRecurring: false),

        new(TransactionCategoryTaxonomy.ShoppingRetail,
            ["amazon", "flipkart", "myntra", "shopping", "retail", "online purchase"],
            Direction.ExpenseOnly, IsRecurring: false),

        new(TransactionCategoryTaxonomy.SubscriptionMemberships,
            ["netflix", "hotstar", "spotify", "prime", "gym", "club", "magazine", "cloud storage"],
            Direction.ExpenseOnly, IsRecurring: true),

        new(TransactionCategoryTaxonomy.TravelHolidays,
            ["flight", "hotel", "makemytrip", "goibibo", "irctc", "train ticket", "tourism"],
            Direction.ExpenseOnly, IsRecurring: false),

        new(TransactionCategoryTaxonomy.PersonalCareLifestyle,
            ["salon", "spa", "beauty", "cosmetics", "clothing", "tailor"],
            Direction.ExpenseOnly, IsRecurring: false),

        new(TransactionCategoryTaxonomy.CharityDonations,
            ["donation", "charity", "ngo", "temple", "religious", "zakat", "tithe"],
            Direction.ExpenseOnly, IsRecurring: false),

        new(TransactionCategoryTaxonomy.GovernmentTax,
            ["income tax", "gst", "tds", "challan", "stamp duty", "registration fee", "fine", "penalty"],
            Direction.ExpenseOnly, IsRecurring: false),

        new(TransactionCategoryTaxonomy.AtmCashWithdrawal,
            ["atm", "cash withdrawal", "cash deposit"],
            Direction.ExpenseOnly, IsRecurring: false),

        // ── Direction-ambiguous rules (isCredit disambiguates) ───────────────
        // Interest: credit = Interest Income; debit = Government & Tax-ish
        // but debit-side interest typically belongs to EMI / credit-card
        // charges already matched above. Here we default ambiguous interest
        // to Income when credit; otherwise leave for later rules.
        new(TransactionCategoryTaxonomy.InterestIncome,
            ["interest credit", "int.cr", "interest on fd", "savings interest", "fd interest"],
            Direction.IncomeOnly, IsRecurring: true),

        // Insurance: credit = Refund/Reversal bucket handled above;
        //            debit  = Insurance Premium (already handled below).
        new(TransactionCategoryTaxonomy.InsurancePremium,
            ["insurance", "lic", "premium", "term plan"],
            Direction.ExpenseOnly, IsRecurring: true),

        // ── Transfers (fall through last) ────────────────────────────────────
        new(TransactionCategoryTaxonomy.TransferInterAccount,
            ["neft", "imps", "rtgs", "upi", "transfer", "google pay", "phonepe", "paytm", "self transfer"],
            Direction.Either, IsRecurring: false),
    ];

    /// <summary>
    /// Categorise a transaction description (direction unknown / expense default).
    /// Kept for backward compatibility — prefer
    /// <see cref="Categorise(string, bool)"/> when the credit/debit flag is known.
    /// </summary>
    public CategorisationResult Categorise(string description)
        => Categorise(description, isCredit: false);

    /// <summary>
    /// Categorise a transaction description using the direction flag to resolve
    /// ambiguous keywords (e.g., "INTEREST" → income when credit, expense-side
    /// interest would normally map to a debt category).
    /// </summary>
    /// <param name="description">Raw transaction description (case-insensitive).</param>
    /// <param name="isCredit"><c>true</c> for credit / income transactions, <c>false</c> for debits.</param>
    public CategorisationResult Categorise(string description, bool isCredit)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            return new CategorisationResult(
                TransactionCategoryTaxonomy.Uncategorized,
                SubCategory: null,
                Confidence: 0.5m,
                IsIncome: isCredit,
                IsLikelyRecurring: false);
        }

        var lower = description.ToLowerInvariant();
        // Pad with spaces so keywords prefixed with a space (e.g., " emi")
        // match only on word boundaries and don't produce false positives
        // like "premium" → "emi" or "reMI"nder.
        var padded = " " + lower + " ";

        foreach (var rule in Rules)
        {
            // Skip rules that don't match the direction.
            if (rule.Direction == Direction.IncomeOnly && !isCredit) continue;
            if (rule.Direction == Direction.ExpenseOnly && isCredit) continue;

            var matchedKeyword = rule.Keywords
                .FirstOrDefault(k => padded.Contains(k, StringComparison.Ordinal));

            if (matchedKeyword is not null)
            {
                var isIncome = rule.Direction switch
                {
                    Direction.IncomeOnly => true,
                    Direction.ExpenseOnly => false,
                    _ => isCredit,
                };

                // Transfer rows are excluded from both income and expense
                // totals by downstream generators; preserve direction so
                // callers can still observe it.
                return new CategorisationResult(
                    Category: rule.Name,
                    SubCategory: matchedKeyword.Length > 3
                        ? CultureInfo.InvariantCulture.TextInfo.ToTitleCase(matchedKeyword.Trim())
                        : null,
                    Confidence: 1.0m,
                    IsIncome: isIncome,
                    IsLikelyRecurring: rule.IsRecurring);
            }
        }

        // Unknown description — use the direction to at least classify income
        // vs. expense and fall through to a catch-all.
        var fallbackCategory = isCredit
            ? TransactionCategoryTaxonomy.OtherIncome
            : TransactionCategoryTaxonomy.Uncategorized;

        return new CategorisationResult(
            Category: fallbackCategory,
            SubCategory: null,
            Confidence: 0.5m,
            IsIncome: isCredit,
            IsLikelyRecurring: false);
    }

    /// <summary>Rule definition — name, keywords, direction, recurrence hint.</summary>
    private sealed record CategoryRule(
        string Name,
        string[] Keywords,
        Direction Direction,
        bool IsRecurring);
}

/// <summary>
/// Result of categorizing a single transaction description using the
/// keyword-based fallback engine.
/// </summary>
/// <param name="Category">One of the 30 category names from
/// <see cref="TransactionCategoryTaxonomy"/>.</param>
/// <param name="SubCategory">Optional finer-grained label (matched keyword).</param>
/// <param name="Confidence">Confidence in <c>[0, 1]</c>. <c>1.0</c> for a
/// keyword match, <c>0.5</c> for the "Uncategorized" fallback.</param>
/// <param name="IsIncome">Whether the transaction is income (credit).</param>
/// <param name="IsLikelyRecurring">Whether the matched category is inherently
/// recurring (parity with the GPT response contract).</param>
public record CategorisationResult(
    string Category,
    string? SubCategory,
    decimal Confidence,
    bool IsIncome,
    bool IsLikelyRecurring = false);
