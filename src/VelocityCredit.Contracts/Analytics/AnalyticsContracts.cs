using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Contracts.Analytics;

/// <summary>Transaction log summary for list views.</summary>
public sealed class TransactionLogSummaryDto
{
    public Guid Id { get; init; }
    public string FileName { get; init; } = string.Empty;
    public DateTime CreatedAtUtc { get; init; }
    public int RecordCount { get; init; }
    public ParseStatus ParseStatus { get; init; }
    public string? BankName { get; init; }
}

/// <summary>Detailed transaction log with parse info.</summary>
public sealed class TransactionLogDto
{
    public Guid Id { get; init; }
    public string FileName { get; init; } = string.Empty;
    public int RecordCount { get; init; }
    public ParseStatus ParseStatus { get; init; }
    public string? BankName { get; init; }
    public string? ParseErrors { get; init; }
    public long? ParseDurationMs { get; init; }
    public Guid? FinancialStatementId { get; init; }
}

/// <summary>Single parsed transaction record.</summary>
public sealed class TransactionRecordDto
{
    public Guid Id { get; init; }
    public DateOnly TransactionDate { get; init; }
    public string Description { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public TransactionType TransactionType { get; init; }
    public string Category { get; init; } = string.Empty;
    public string? SubCategory { get; init; }
    public bool IsRecurring { get; init; }
    public string? RecurrencePattern { get; init; }
    public string EffectiveCategory { get; init; } = string.Empty;
    public decimal? RunningBalance { get; init; }
}

/// <summary>Full financial statement.</summary>
public sealed class FinancialStatementDto
{
    public Guid Id { get; init; }
    public Guid TransactionLogId { get; init; }
    public DateOnly PeriodStart { get; init; }
    public DateOnly PeriodEnd { get; init; }
    public decimal TotalIncome { get; init; }
    public decimal TotalExpenses { get; init; }
    public decimal NetSavings { get; init; }
    public decimal SavingsRate { get; init; }
    public decimal AverageMonthlyIncome { get; init; }
    public decimal AverageMonthlyExpenses { get; init; }
    public string IncomeBreakdown { get; init; } = "{}";
    public string ExpenseBreakdown { get; init; } = "{}";
    public string MonthlyTrends { get; init; } = "[]";
    public string TopExpenseCategories { get; init; } = "[]";
    public decimal? IncomeStabilityScore { get; init; }
    public decimal? RecurringExpenseTotal { get; init; }
    public int TransactionCount { get; init; }
    public DateTime GeneratedAt { get; init; }
}

/// <summary>Income analysis derived from financial statement.</summary>
public sealed class IncomeAnalysisDto
{
    public decimal TotalIncome { get; init; }
    public decimal AverageMonthlyIncome { get; init; }
    public string IncomeBreakdown { get; init; } = "{}";
    public decimal? IncomeStabilityScore { get; init; }
    public string MonthlyIncomeTrend { get; init; } = "[]";
}

/// <summary>Expense analysis derived from financial statement.</summary>
public sealed class ExpenseAnalysisDto
{
    public decimal TotalExpenses { get; init; }
    public decimal AverageMonthlyExpenses { get; init; }
    public string ExpenseBreakdown { get; init; } = "{}";
    public string TopExpenseCategories { get; init; } = "[]";
    public string MonthlyExpenseTrend { get; init; } = "[]";
    public decimal? RecurringExpenseTotal { get; init; }
}

/// <summary>Savings analysis derived from financial statement.</summary>
public sealed class SavingsAnalysisDto
{
    public decimal TotalIncome { get; init; }
    public decimal TotalExpenses { get; init; }
    public decimal NetSavings { get; init; }
    public decimal SavingsRate { get; init; }
    public string MonthlySavingsTrend { get; init; } = "[]";
    public string SavingsRateCategory { get; init; } = string.Empty;
}
