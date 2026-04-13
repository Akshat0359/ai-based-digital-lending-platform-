using System.Globalization;

namespace VelocityCredit.Application.Analytics;

/// <summary>
/// Keyword-based transaction categorization engine for Indian banking patterns.
/// Registered as singleton in DI.
/// </summary>
public class TransactionCategorizationEngine
{
    private static readonly IReadOnlyList<CategoryRule> Rules =
    [
        new("Salary Income", ["salary", "payroll", "ctc", "stipend", "wages"], true),
        new("Freelance", ["freelance", "consulting", "invoice", "professional fee"], true),
        new("Interest Income", ["interest credit", "int.cr", "interest on fd", "savings interest"], true),
        new("Refund", ["refund", "reversal", "cashback"], true),
        new("EMI / Loan", ["emi", "loan repay", "instalment", "home loan", "car loan"], false),
        new("Rent", ["rent", "housing", "pg", "hostel", "landlord"], false),
        new("Groceries", ["swiggy", "zomato", "bigbasket", "blinkit", "grocer", "dmart", "more"], false),
        new("Utilities", ["electricity", "water", "broadband", "gas", "mobile recharge", "jio", "airtel"], false),
        new("Insurance", ["insurance", "lic", "premium", "health insurance", "term plan"], false),
        new("Fuel", ["petrol", "diesel", "fuel", "hp", "bpcl", "iocl"], false),
        new("Education", ["school", "college", "university", "tuition", "coursera", "udemy"], false),
        new("Medical", ["hospital", "pharmacy", "medical", "apollo", "doctor", "diagnostic"], false),
        new("Shopping", ["amazon", "flipkart", "myntra", "shopping", "retail"], false),
        new("Entertainment", ["netflix", "hotstar", "spotify", "movie", "pvr", "inox"], false),
        new("ATM / Cash", ["atm", "cash withdrawal", "cash deposit"], false),
        new("Transfer", ["neft", "imps", "rtgs", "upi", "transfer", "google pay", "phonepe", "paytm"], false),
    ];

    public CategorisationResult Categorise(string description)
    {
        var lower = description.ToLowerInvariant();

        foreach (var rule in Rules)
        {
            var matchedKeyword = rule.Keywords
                .FirstOrDefault(k => lower.Contains(k, StringComparison.Ordinal));

            if (matchedKeyword is not null)
            {
                return new CategorisationResult(
                    Category: rule.Name,
                    SubCategory: matchedKeyword.Length > 3
                        ? CultureInfo.CurrentCulture.TextInfo.ToTitleCase(matchedKeyword)
                        : null,
                    Confidence: 1.0m,
                    IsIncome: rule.IsIncome);
            }
        }

        return new CategorisationResult("Other", null, 0.5m, false);
    }
}

public record CategoryRule(string Name, string[] Keywords, bool IsIncome);

public record CategorisationResult(
    string Category,
    string? SubCategory,
    decimal Confidence,
    bool IsIncome);
