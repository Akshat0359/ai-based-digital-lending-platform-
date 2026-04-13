using VelocityCredit.Contracts.Analytics;
using VelocityCredit.Domain.Entities.Analytics;

namespace VelocityCredit.Application.Analytics;

/// <summary>
/// Extension methods for mapping Analytics domain entities to DTOs.
/// Follows the same pattern as <see cref="Lending.LendingMappings"/>.
/// </summary>
internal static class AnalyticsMappings
{
    internal static TransactionLogSummaryDto ToSummaryDto(this TransactionLog l) => new()
    {
        Id = l.Id,
        FileName = l.FileName,
        CreatedAtUtc = l.CreatedAtUtc,
        RecordCount = l.RecordCount,
        ParseStatus = l.ParseStatus,
        BankName = l.BankName
    };

    internal static TransactionLogDto ToDto(this TransactionLog l) => new()
    {
        Id = l.Id,
        FileName = l.FileName,
        RecordCount = l.RecordCount,
        ParseStatus = l.ParseStatus,
        BankName = l.BankName,
        ParseErrors = l.ParseErrors,
        ParseDurationMs = l.ParseDurationMs,
        FinancialStatementId = l.FinancialStatement?.Id
    };

    internal static TransactionRecordDto ToDto(this TransactionRecord r) => new()
    {
        Id = r.Id,
        TransactionDate = r.TransactionDate,
        Description = r.Description,
        Amount = r.Amount,
        TransactionType = r.TransactionType,
        Category = r.Category,
        SubCategory = r.SubCategory,
        IsRecurring = r.IsRecurring,
        RecurrencePattern = r.RecurrencePattern,
        EffectiveCategory = r.GetEffectiveCategory(),
        RunningBalance = r.RunningBalance
    };

    internal static FinancialStatementDto ToDto(this FinancialStatement s) => new()
    {
        Id = s.Id,
        TransactionLogId = s.TransactionLogId,
        PeriodStart = s.PeriodStart,
        PeriodEnd = s.PeriodEnd,
        TotalIncome = s.TotalIncome,
        TotalExpenses = s.TotalExpenses,
        NetSavings = s.NetSavings,
        SavingsRate = s.SavingsRate,
        AverageMonthlyIncome = s.AverageMonthlyIncome,
        AverageMonthlyExpenses = s.AverageMonthlyExpenses,
        IncomeBreakdown = s.IncomeBreakdown,
        ExpenseBreakdown = s.ExpenseBreakdown,
        MonthlyTrends = s.MonthlyTrends,
        TopExpenseCategories = s.TopExpenseCategories,
        IncomeStabilityScore = s.IncomeStabilityScore,
        RecurringExpenseTotal = s.RecurringExpenseTotal,
        TransactionCount = s.TransactionCount,
        GeneratedAt = s.GeneratedAt
    };
}
