using System.ComponentModel;
using Microsoft.SemanticKernel;

namespace VelocityCredit.Infrastructure.AI.Chatbot.Plugins;

/// <summary>
/// Semantic Kernel plugin for frequently asked questions about VelocityCredit.
/// Uses in-memory keyword matching (no vector DB for prototype).
/// </summary>
public sealed class FaqPlugin
{
    private static readonly Dictionary<string, string> FaqEntries = new(StringComparer.OrdinalIgnoreCase)
    {
        ["CIBIL score requirement minimum"] =
            "Minimum CIBIL score varies by product: Personal Loan ≥ 650, Business Loan ≥ 700, Education Loan ≥ 600, Emergency Loan ≥ 550.",
        ["documents required personal loan"] =
            "Personal Loan documents: PAN card, Aadhaar card, last 3 months salary slips, 6 months bank statement, address proof.",
        ["documents required business loan"] =
            "Business Loan documents: GST registration, ITR for last 2 years, business proof, bank statements (12 months), PAN & Aadhaar.",
        ["interest rate range"] =
            "Interest rates: Personal 10.5-18%, Business 12-21%, Education 8.5-14%, Emergency 15-24%.",
        ["processing time how long"] =
            "Typical processing: Personal 2-5 days, Business 5-10 days, Education 3-7 days, Emergency 24-48 hours.",
        ["prepayment foreclosure penalty"] =
            "Prepayment: No penalty after 6 months for floating rate loans. Fixed rate loans may have 2-4% foreclosure charges.",
        ["EMI calculation formula"] =
            "EMI = P × r × (1+r)^n / ((1+r)^n - 1), where P = principal, r = monthly rate, n = tenure months.",
        ["missed payment late consequences"] =
            "Late payment: 2% penalty on overdue EMI, CIBIL score impact (-50 to -100 points), legal notice after 90 days.",
        ["DTI debt income ratio"] =
            "Debt-to-Income ratio should be below 40%. Calculate: (Total monthly debt payments / Gross monthly income) × 100.",
        ["eligibility criteria check"] =
            "Eligibility: Indian resident, age 21-65, stable income source, CIBIL score above product minimum, DTI below 50%.",
        ["loan tenure period"] =
            "Tenure: Personal 12-60 months, Business 12-84 months, Education 12-120 months, Emergency 3-24 months.",
        ["security collateral"] =
            "Personal and Emergency loans are unsecured. Business loans above ₹25L may require collateral. Education loans above ₹7.5L require collateral.",
        ["maximum loan amount limit"] =
            "Max amount: Personal ₹25L, Business ₹2Cr, Education ₹1Cr, Emergency ₹5L. Actual limit depends on income and CIBIL score.",
        ["credit score improve tips"] =
            "Improve CIBIL: Pay EMIs on time, keep credit utilization below 30%, avoid multiple loan applications, maintain a credit mix.",
        ["application status track"] =
            "Track your application in the dashboard. Stages: Submitted → Under Review → Verified → Approved/Rejected → Disbursed.",
    };

    /// <summary>
    /// Searches FAQ entries by keyword overlap scoring.
    /// </summary>
    [KernelFunction("search_faq")]
    [Description("Search VelocityCredit FAQ for answers about loan products, eligibility, documents, rates, and policies")]
    public string SearchFaq(
        [Description("The user's question about loans or credit")] string query)
    {
        if (string.IsNullOrWhiteSpace(query))
            return "Please provide a question to search for.";

        var queryWords = query
            .Split([' ', '?', ',', '.'], StringSplitOptions.RemoveEmptyEntries)
            .Select(w => w.ToLowerInvariant())
            .ToHashSet();

        var bestMatch = FaqEntries
            .Select(kvp =>
            {
                var keyWords = kvp.Key
                    .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                    .Select(w => w.ToLowerInvariant())
                    .ToHashSet();
                var overlap = queryWords.Intersect(keyWords).Count();
                var score = queryWords.Count > 0
                    ? (float)overlap / queryWords.Count
                    : 0f;
                return (kvp.Value, score);
            })
            .OrderByDescending(x => x.score)
            .FirstOrDefault();

        return bestMatch.score > 0.1f
            ? bestMatch.Value
            : "I couldn't find a specific FAQ answer. Please ask about loan products, eligibility, documents, interest rates, or processing times.";
    }
}
