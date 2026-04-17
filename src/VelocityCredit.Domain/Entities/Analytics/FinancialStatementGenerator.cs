using System.Text.Json;
using VelocityCredit.Domain.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Domain.Entities.Analytics;

/// <summary>
/// Provides factory and recalculation methods for <see cref="FinancialStatement"/>.
/// Separated from entity properties to keep entity file within size limits.
/// </summary>
public static class FinancialStatementGenerator
{
    private const string LegacyTransferCategory = "Transfer";
    private const string TaxonomyTransferCategory = "Transfer (Inter-Account)";

    /// <summary>
    /// Factory method that generates a FinancialStatement from parsed transaction records.
    /// Calculates all aggregations, breakdowns, trends, and scores.
    /// </summary>
    public static FinancialStatement Generate(
        IReadOnlyList<TransactionRecord> transactions,
        Guid userId,
        Guid? borrowerId,
        Guid transactionLogId)
    {
        ArgumentNullException.ThrowIfNull(transactions);

        var statement = new FinancialStatement
        {
            TransactionLogId = transactionLogId,
            UserId = userId,
            BorrowerId = borrowerId,
            TransactionCount = transactions.Count,
            GeneratedAt = DateTime.UtcNow,
        };

        if (transactions.Count == 0)
        {
            statement.IncomeBreakdown = "{}";
            statement.ExpenseBreakdown = "{}";
            statement.MonthlyTrends = "[]";
            statement.TopExpenseCategories = "[]";
            return statement;
        }

        PopulateAggregates(statement, transactions);
        return statement;
    }

    /// <summary>Recalculates all aggregations (called when user overrides transaction categories).</summary>
    public static void Regenerate(FinancialStatement statement, IReadOnlyList<TransactionRecord> transactions)
    {
        ArgumentNullException.ThrowIfNull(statement);
        ArgumentNullException.ThrowIfNull(transactions);

        statement.TransactionCount = transactions.Count;
        statement.GeneratedAt = DateTime.UtcNow;

        if (transactions.Count == 0)
        {
            statement.PeriodStart = default;
            statement.PeriodEnd = default;
            statement.TotalIncome = 0;
            statement.TotalExpenses = 0;
            statement.NetSavings = 0;
            statement.SavingsRate = 0;
            statement.AverageMonthlyIncome = 0;
            statement.AverageMonthlyExpenses = 0;
            statement.IncomeBreakdown = "{}";
            statement.ExpenseBreakdown = "{}";
            statement.MonthlyTrends = "[]";
            statement.TopExpenseCategories = "[]";
            statement.IncomeStabilityScore = null;
            statement.RecurringExpenseTotal = null;
            return;
        }

        PopulateAggregates(statement, transactions);
    }

    private static void PopulateAggregates(
        FinancialStatement statement,
        IReadOnlyList<TransactionRecord> transactions)
    {
        // Period
        statement.PeriodStart = transactions.Min(t => t.TransactionDate);
        statement.PeriodEnd = transactions.Max(t => t.TransactionDate);

        // Exclude transfers from income/expense totals
        var nonTransferTxns = transactions
            .Where(t => !IsTransferCategory(t.GetEffectiveCategory()))
            .ToList();

        // Income & Expenses
        statement.TotalIncome = MoneyConstants.Round(
            nonTransferTxns.Where(t => t.TransactionType == TransactionType.Credit).Sum(t => t.Amount));
        statement.TotalExpenses = MoneyConstants.Round(
            nonTransferTxns.Where(t => t.TransactionType == TransactionType.Debit).Sum(t => t.Amount));
        statement.NetSavings = MoneyConstants.Round(statement.TotalIncome - statement.TotalExpenses);
        statement.SavingsRate = statement.TotalIncome > 0
            ? MoneyConstants.Round(statement.NetSavings / statement.TotalIncome * 100m)
            : 0m;

        // Monthly calculations
        int months = CalculateMonthSpan(statement.PeriodStart, statement.PeriodEnd);
        statement.AverageMonthlyIncome = months > 0 ? MoneyConstants.Round(statement.TotalIncome / months) : statement.TotalIncome;
        statement.AverageMonthlyExpenses = months > 0 ? MoneyConstants.Round(statement.TotalExpenses / months) : statement.TotalExpenses;

        // Breakdowns
        statement.IncomeBreakdown = BuildCategoryBreakdown(nonTransferTxns, TransactionType.Credit);
        statement.ExpenseBreakdown = BuildCategoryBreakdown(nonTransferTxns, TransactionType.Debit);
        statement.MonthlyTrends = BuildMonthlyTrends(nonTransferTxns);
        statement.TopExpenseCategories = BuildTopExpenseCategories(nonTransferTxns);

        // Recurring expenses
        statement.RecurringExpenseTotal = MoneyConstants.Round(
            nonTransferTxns.Where(t => t.TransactionType == TransactionType.Debit && t.IsRecurring).Sum(t => t.Amount));

        // Income stability score (requires ≥ 3 months)
        statement.IncomeStabilityScore = CalculateIncomeStabilityScore(
            nonTransferTxns, months, statement.PeriodStart, statement.PeriodEnd);
    }

    private static string BuildCategoryBreakdown(List<TransactionRecord> txns, TransactionType type)
    {
        var breakdown = txns
            .Where(t => t.TransactionType == type)
            .GroupBy(t => t.GetEffectiveCategory())
            .ToDictionary(g => g.Key, g => MoneyConstants.Round(g.Sum(t => t.Amount)));
        return JsonSerializer.Serialize(breakdown);
    }

    private static string BuildMonthlyTrends(List<TransactionRecord> txns)
    {
        var trends = txns
            .GroupBy(t => new { t.TransactionDate.Year, t.TransactionDate.Month })
            .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Month)
            .Select(g => new
            {
                month = $"{g.Key.Year:D4}-{g.Key.Month:D2}",
                income = MoneyConstants.Round(g.Where(t => t.TransactionType == TransactionType.Credit).Sum(t => t.Amount)),
                expense = MoneyConstants.Round(g.Where(t => t.TransactionType == TransactionType.Debit).Sum(t => t.Amount)),
            })
            .ToList();
        return JsonSerializer.Serialize(trends);
    }

    private static string BuildTopExpenseCategories(List<TransactionRecord> txns)
    {
        var top = txns
            .Where(t => t.TransactionType == TransactionType.Debit)
            .GroupBy(t => t.GetEffectiveCategory())
            .OrderByDescending(g => g.Sum(t => t.Amount))
            .Take(5)
            .Select(g => new { category = g.Key, amount = MoneyConstants.Round(g.Sum(t => t.Amount)) })
            .ToList();
        return JsonSerializer.Serialize(top);
    }

    private static decimal? CalculateIncomeStabilityScore(
        List<TransactionRecord> txns,
        int months,
        DateOnly periodStart,
        DateOnly periodEnd)
    {
        if (months < 3)
            return null;

        // Build the full month series across the statement period, including
        // months with zero income, so that gaps are correctly reflected as
        // income volatility for credit-risk decisions.
        var incomeByMonth = txns
            .Where(t => t.TransactionType == TransactionType.Credit)
            .GroupBy(t => new { t.TransactionDate.Year, t.TransactionDate.Month })
            .ToDictionary(g => (g.Key.Year, g.Key.Month), g => g.Sum(t => t.Amount));

        var monthlyIncomes = new List<decimal>(months);
        var cursor = new DateOnly(periodStart.Year, periodStart.Month, 1);
        var end = new DateOnly(periodEnd.Year, periodEnd.Month, 1);
        while (cursor <= end)
        {
            monthlyIncomes.Add(
                incomeByMonth.TryGetValue((cursor.Year, cursor.Month), out var income) ? income : 0m);
            cursor = cursor.AddMonths(1);
        }

        if (monthlyIncomes.Count < 3)
            return null;

        decimal mean = monthlyIncomes.Average();
        if (mean < 0.01m)
            return 0m;

        double variance = monthlyIncomes.Average(i => Math.Pow((double)(i - mean), 2));
        double stdDev = Math.Sqrt(variance);
        decimal cv = (decimal)stdDev / mean;
        decimal score = Math.Max(0, 100m * (1m - cv));

        return MoneyConstants.Round(score);
    }

    private static int CalculateMonthSpan(DateOnly start, DateOnly end)
    {
        int months = (end.Year - start.Year) * 12 + (end.Month - start.Month) + 1;
        return Math.Max(1, months);
    }

    private static bool IsTransferCategory(string category) =>
        string.Equals(category, LegacyTransferCategory, StringComparison.OrdinalIgnoreCase)
        || string.Equals(category, TaxonomyTransferCategory, StringComparison.OrdinalIgnoreCase);
}
