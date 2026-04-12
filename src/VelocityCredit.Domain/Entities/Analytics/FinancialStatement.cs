using VelocityCredit.Domain.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Domain.Entities.Analytics;

/// <summary>
/// Aggregated financial summary generated from parsed transactions.
/// The core output of the Log Analyzer feature — used for borrower dashboards
/// and (in Phase 4) as input to AI credit scoring.
/// One statement per upload (unique constraint on TransactionLogId).
/// </summary>
public class FinancialStatement : BaseEntity
{
    // ── Relationships ─────────────────────────────────────────────────────────
    public Guid TransactionLogId { get; set; }
    public Guid UserId { get; set; }
    public Guid? BorrowerId { get; set; }

    // ── Period ────────────────────────────────────────────────────────────────
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }

    // ── Aggregates ────────────────────────────────────────────────────────────
    public decimal TotalIncome { get; set; }
    public decimal TotalExpenses { get; set; }
    public decimal NetSavings { get; set; }
    /// <summary>(NetSavings / TotalIncome) × 100.</summary>
    public decimal SavingsRate { get; set; }
    public decimal AverageMonthlyIncome { get; set; }
    public decimal AverageMonthlyExpenses { get; set; }

    // ── JSON Breakdowns ───────────────────────────────────────────────────────
    /// <summary>{ "Salary": 150000, "Freelance": 30000, ... }</summary>
    public string IncomeBreakdown { get; set; } = "{}";
    /// <summary>{ "Rent": 25000, "EMI": 15000, "Groceries": 8000, ... }</summary>
    public string ExpenseBreakdown { get; set; } = "{}";
    /// <summary>[{ "month": "2026-01", "income": 50000, "expense": 35000 }, ...]</summary>
    public string MonthlyTrends { get; set; } = "[]";
    /// <summary>Top 5 expense categories by amount.</summary>
    public string TopExpenseCategories { get; set; } = "[]";

    // ── Scores & Metrics ──────────────────────────────────────────────────────
    /// <summary>Standard deviation-based score: high = stable income. Null if &lt; 3 months data.</summary>
    public decimal? IncomeStabilityScore { get; set; }
    public decimal? RecurringExpenseTotal { get; set; }
    public int TransactionCount { get; set; }
    public DateTime GeneratedAt { get; set; }

    // ── Navigation ────────────────────────────────────────────────────────────
    public TransactionLog? TransactionLog { get; set; }
}
