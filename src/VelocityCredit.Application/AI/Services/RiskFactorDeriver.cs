using System.Globalization;
using VelocityCredit.Application.Abstractions.AI;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.ValueObjects;

namespace VelocityCredit.Application.AI.Services;

/// <summary>
/// Default <see cref="IRiskFactorDeriver"/> implementation. Uses a fixed
/// set of financial heuristics keyed off the borrower's CIBIL score, DTI
/// ratio, monthly income, delinquency history, and the feature-importance
/// output from the credit-scoring model.
/// </summary>
public sealed class RiskFactorDeriver : IRiskFactorDeriver
{
    private const int RiskFactorCap = 5;
    private const int SuggestionCap = 5;

    public (IReadOnlyList<string> RiskFactors, IReadOnlyList<string> Suggestions) Derive(
        Borrower borrower,
        LoanProduct product,
        CreditScoringFeatures features,
        CreditScoreResult scoreResult,
        decimal proposedEmi)
    {
        ArgumentNullException.ThrowIfNull(borrower);
        ArgumentNullException.ThrowIfNull(product);
        ArgumentNullException.ThrowIfNull(features);
        ArgumentNullException.ThrowIfNull(scoreResult);

        // Each entry holds a severity weight used to sort the final list.
        var risks = new List<(double Weight, string Message)>();
        var suggestions = new List<string>();

        EvaluateCibilScore(borrower, product, risks, suggestions);
        EvaluateDebtToIncome(features, product, proposedEmi, risks, suggestions);
        EvaluateIncome(borrower, product, risks, suggestions);
        EvaluateDelinquency(features, risks, suggestions);
        EvaluateCreditDepth(features, risks, suggestions);
        EvaluateModelSignal(scoreResult, risks, suggestions);

        var orderedRisks = risks
            .OrderByDescending(r => r.Weight)
            .Select(r => r.Message)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(RiskFactorCap)
            .ToList();

        var orderedSuggestions = suggestions
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(SuggestionCap)
            .ToList();

        return (orderedRisks, orderedSuggestions);
    }

    private static void EvaluateCibilScore(
        Borrower borrower, LoanProduct product,
        List<(double, string)> risks, List<string> suggestions)
    {
        if (borrower.CibilScore is null)
        {
            risks.Add((0.9, "CIBIL score is not available; bureau report must be pulled before approval."));
            suggestions.Add("Complete a CIBIL bureau pull to produce a verified credit history.");
            return;
        }

        int score = borrower.CibilScore.Value;
        int? required = product.MinCibilScore;

        if (required.HasValue && score < required.Value)
        {
            int gap = required.Value - score;
            risks.Add((1.0, $"CIBIL score ({score}) is {gap} points below the minimum required ({required.Value}) for {product.Name}."));
            suggestions.Add("Improve your CIBIL score by paying EMIs/credit-card bills on time and keeping credit utilisation below 30%.");
        }
        else if (score < 700)
        {
            risks.Add((0.7, $"CIBIL score ({score}) is below the 700 threshold lenders consider 'good'."));
            suggestions.Add("Target a CIBIL score of 750+ before applying for larger unsecured loans.");
        }
    }

    private static void EvaluateDebtToIncome(
        CreditScoringFeatures features, LoanProduct product, decimal proposedEmi,
        List<(double, string)> risks, List<string> suggestions)
    {
        decimal dti = features.DtiRatio;
        decimal cap = product.MaxDebtToIncomeRatio ?? 0.50m;
        string dtiPct = (dti * 100m).ToString("F1", CultureInfo.InvariantCulture);
        string capPct = (cap * 100m).ToString("F0", CultureInfo.InvariantCulture);

        if (dti > cap)
        {
            risks.Add((1.0, $"Debt-to-Income ratio ({dtiPct}%) exceeds the product limit ({capPct}%)."));
            suggestions.Add("Reduce existing EMIs or request a smaller loan amount to bring DTI within policy.");
        }
        else if (dti > 0.40m)
        {
            risks.Add((0.6, $"Debt-to-Income ratio ({dtiPct}%) is elevated; most lenders prefer below 40%."));
            suggestions.Add("Consolidate existing debts or extend tenure to lower monthly obligations.");
        }

        if (features.MonthlyIncome > 0 && proposedEmi > features.MonthlyIncome * 0.40m)
        {
            suggestions.Add("The proposed EMI is more than 40% of income — consider a longer tenure to reduce monthly burden.");
        }
    }

    private static void EvaluateIncome(
        Borrower borrower, LoanProduct product,
        List<(double, string)> risks, List<string> suggestions)
    {
        if (product.MinMonthlyIncome is decimal minIncome && borrower.MonthlyIncome < minIncome)
        {
            risks.Add((0.9, $"Monthly income (₹{borrower.MonthlyIncome:N0}) is below the minimum required (₹{minIncome:N0}) for {product.Name}."));
            suggestions.Add("Add a co-applicant or guarantor with sufficient income to meet eligibility.");
        }
    }

    private static void EvaluateDelinquency(
        CreditScoringFeatures features,
        List<(double, string)> risks, List<string> suggestions)
    {
        int totalDpd = features.TimesPastDue30 + features.TimesPastDue60 + features.TimesDelinquent;
        if (totalDpd > 0)
        {
            risks.Add((0.8, $"Credit bureau shows {totalDpd} past-due/delinquent event(s) in the recent history."));
            suggestions.Add("Clear any outstanding past-due amounts and maintain on-time payments for at least 6 months.");
        }
    }

    private static void EvaluateCreditDepth(
        CreditScoringFeatures features,
        List<(double, string)> risks, List<string> suggestions)
    {
        if (features.TotalEnquiries >= 6)
        {
            risks.Add((0.5, $"High bureau enquiry activity ({features.TotalEnquiries} pulls) suggests credit hunger."));
            suggestions.Add("Avoid applying for multiple credit products in a short window; wait 3–6 months between enquiries.");
        }

        if (features.TotalTradeLines == 0)
        {
            risks.Add((0.4, "No existing credit trade-lines — the bureau has limited repayment history to evaluate."));
            suggestions.Add("Build credit history with a secured card or small consumer-durable loan before applying for larger tickets.");
        }
        else if (features.ActiveTradeLines > 6)
        {
            risks.Add((0.45, $"{features.ActiveTradeLines} active trade-lines currently open — high credit exposure."));
        }
    }

    private static void EvaluateModelSignal(
        CreditScoreResult scoreResult,
        List<(double, string)> risks, List<string> suggestions)
    {
        if (scoreResult.DefaultProbability >= 0.35m)
        {
            risks.Add((0.95, $"Model-predicted default probability is high ({scoreResult.DefaultProbability:P1})."));
            suggestions.Add("Strengthen the application with collateral, a co-applicant, or a smaller ticket size to reduce modelled risk.");
        }
        else if (scoreResult.DefaultProbability >= 0.20m)
        {
            risks.Add((0.55, $"Model-predicted default probability is moderate ({scoreResult.DefaultProbability:P1})."));
        }

        // Highlight the top feature importance driver, if any.
        if (scoreResult.FeatureImportance is { Count: > 0 })
        {
            var topFactor = scoreResult.FeatureImportance
                .OrderByDescending(kv => Math.Abs(kv.Value))
                .First();
            if (!string.IsNullOrWhiteSpace(topFactor.Key) && Math.Abs(topFactor.Value) > 0.01f)
            {
                risks.Add((0.5, $"Top risk driver flagged by the scoring model: '{topFactor.Key}'."));
            }
        }
    }
}
