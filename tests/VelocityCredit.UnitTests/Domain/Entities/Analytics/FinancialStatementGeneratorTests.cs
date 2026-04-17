using VelocityCredit.Domain.Entities.Analytics;
using VelocityCredit.Domain.Enums;
using FluentAssertions;
using Xunit;

namespace VelocityCredit.UnitTests.Domain.Entities.Analytics;

[Trait("Category", "Unit")]
[Trait("Feature", "Analytics")]
[Trait("Entity", "FinancialStatement")]
public class FinancialStatementGeneratorTests
{
    private readonly Guid _userId = Guid.NewGuid();
    private readonly Guid _borrowerId = Guid.NewGuid();
    private readonly Guid _logId = Guid.NewGuid();

    // ── Generate — Empty Transactions ─────────────────────────────────────────

    [Fact]
    public void Generate_WithEmptyList_ReturnsStatementWithZeros()
    {
        var statement = FinancialStatementGenerator.Generate([], _userId, _borrowerId, _logId);

        statement.TransactionLogId.Should().Be(_logId);
        statement.UserId.Should().Be(_userId);
        statement.BorrowerId.Should().Be(_borrowerId);
        statement.TransactionCount.Should().Be(0);
        statement.TotalIncome.Should().Be(0);
        statement.TotalExpenses.Should().Be(0);
        statement.IncomeBreakdown.Should().Be("{}");
        statement.ExpenseBreakdown.Should().Be("{}");
        statement.MonthlyTrends.Should().Be("[]");
    }

    // ── Generate — Basic Income & Expense ─────────────────────────────────────

    [Fact]
    public void Generate_WithIncomeAndExpense_CalculatesAggregates()
    {
        var transactions = new List<TransactionRecord>
        {
            CreateRecord("SALARY CREDIT", 50_000m, TransactionType.Credit, "Salary Income",
                new DateOnly(2026, 1, 15)),
            CreateRecord("RENT PAYMENT", 15_000m, TransactionType.Debit, "Rent",
                new DateOnly(2026, 1, 5)),
            CreateRecord("SWIGGY ORDER", 500m, TransactionType.Debit, "Groceries",
                new DateOnly(2026, 1, 20)),
        };

        var statement = FinancialStatementGenerator.Generate(transactions, _userId, _borrowerId, _logId);

        statement.TotalIncome.Should().Be(50_000m);
        statement.TotalExpenses.Should().Be(15_500m);
        statement.NetSavings.Should().Be(34_500m);
        statement.TransactionCount.Should().Be(3);
        statement.PeriodStart.Should().Be(new DateOnly(2026, 1, 5));
        statement.PeriodEnd.Should().Be(new DateOnly(2026, 1, 20));
    }

    // ── Generate — Savings Rate ───────────────────────────────────────────────

    [Fact]
    public void Generate_CalculatesSavingsRate()
    {
        var transactions = new List<TransactionRecord>
        {
            CreateRecord("SALARY", 100_000m, TransactionType.Credit, "Salary Income",
                new DateOnly(2026, 1, 1)),
            CreateRecord("EXPENSE", 70_000m, TransactionType.Debit, "Other",
                new DateOnly(2026, 1, 15)),
        };

        var statement = FinancialStatementGenerator.Generate(transactions, _userId, null, _logId);

        // NetSavings = 30,000; SavingsRate = 30,000 / 100,000 × 100 = 30%
        statement.SavingsRate.Should().Be(30m);
    }

    [Fact]
    public void Generate_WithOnlyExpenses_SavingsRateIsZero()
    {
        var transactions = new List<TransactionRecord>
        {
            CreateRecord("EXPENSE", 5_000m, TransactionType.Debit, "Other",
                new DateOnly(2026, 1, 1)),
        };

        var statement = FinancialStatementGenerator.Generate(transactions, _userId, null, _logId);

        statement.SavingsRate.Should().Be(0m);
    }

    // ── Generate — Transfer Exclusion ─────────────────────────────────────────

    [Fact]
    public void Generate_ExcludesLegacyAndTaxonomyTransfersFromTotals()
    {
        var transactions = new List<TransactionRecord>
        {
            CreateRecord("SALARY", 50_000m, TransactionType.Credit, "Salary Income",
                new DateOnly(2026, 1, 1)),
            CreateRecord("NEFT TO SAVINGS", 20_000m, TransactionType.Debit, "Transfer",
                new DateOnly(2026, 1, 5)),
            CreateRecord("UPI TO OWN ACCOUNT", 5_000m, TransactionType.Debit, "Transfer (Inter-Account)",
                new DateOnly(2026, 1, 7)),
            CreateRecord("RENT", 10_000m, TransactionType.Debit, "Rent",
                new DateOnly(2026, 1, 10)),
        };

        var statement = FinancialStatementGenerator.Generate(transactions, _userId, null, _logId);

        // Transfer should be excluded from expenses
        statement.TotalIncome.Should().Be(50_000m);
        statement.TotalExpenses.Should().Be(10_000m);
    }

    // ── Generate — Income Stability Score ─────────────────────────────────────

    [Fact]
    public void Generate_WithLessThan3Months_StabilityScoreIsNull()
    {
        var transactions = new List<TransactionRecord>
        {
            CreateRecord("SALARY", 50_000m, TransactionType.Credit, "Salary Income",
                new DateOnly(2026, 1, 1)),
            CreateRecord("SALARY", 50_000m, TransactionType.Credit, "Salary Income",
                new DateOnly(2026, 2, 1)),
        };

        var statement = FinancialStatementGenerator.Generate(transactions, _userId, null, _logId);

        statement.IncomeStabilityScore.Should().BeNull();
    }

    [Fact]
    public void Generate_WithIdenticalMonthlyIncome_StabilityScoreIs100()
    {
        var transactions = new List<TransactionRecord>
        {
            CreateRecord("SALARY", 50_000m, TransactionType.Credit, "Salary Income",
                new DateOnly(2026, 1, 1)),
            CreateRecord("SALARY", 50_000m, TransactionType.Credit, "Salary Income",
                new DateOnly(2026, 2, 1)),
            CreateRecord("SALARY", 50_000m, TransactionType.Credit, "Salary Income",
                new DateOnly(2026, 3, 1)),
        };

        var statement = FinancialStatementGenerator.Generate(transactions, _userId, null, _logId);

        statement.IncomeStabilityScore.Should().Be(100m);
    }

    [Fact]
    public void Generate_WithVariableIncome_StabilityScoreLessThan100()
    {
        var transactions = new List<TransactionRecord>
        {
            CreateRecord("SALARY", 50_000m, TransactionType.Credit, "Salary Income",
                new DateOnly(2026, 1, 1)),
            CreateRecord("FREELANCE", 10_000m, TransactionType.Credit, "Freelance",
                new DateOnly(2026, 2, 1)),
            CreateRecord("SALARY", 60_000m, TransactionType.Credit, "Salary Income",
                new DateOnly(2026, 3, 1)),
        };

        var statement = FinancialStatementGenerator.Generate(transactions, _userId, null, _logId);

        statement.IncomeStabilityScore.Should().NotBeNull();
        statement.IncomeStabilityScore.Should().BeLessThan(100m);
        statement.IncomeStabilityScore.Should().BeGreaterThanOrEqualTo(0m);
    }

    // ── Generate — User Category Override ─────────────────────────────────────

    [Fact]
    public void Generate_UsesEffectiveCategoryForBreakdowns()
    {
        var record = CreateRecord("AMBIGUOUS TXN", 1_000m, TransactionType.Debit, "Other",
            new DateOnly(2026, 1, 1));
        record.UserCategoryOverride = "Groceries";

        var transactions = new List<TransactionRecord> { record };
        var statement = FinancialStatementGenerator.Generate(transactions, _userId, null, _logId);

        // Expense breakdown should use "Groceries" (override) not "Other" (engine)
        statement.ExpenseBreakdown.Should().Contain("Groceries");
    }

    // ── Regenerate ────────────────────────────────────────────────────────────

    [Fact]
    public void Regenerate_RecalculatesAllAggregations()
    {
        var transactions = new List<TransactionRecord>
        {
            CreateRecord("SALARY", 50_000m, TransactionType.Credit, "Salary Income",
                new DateOnly(2026, 1, 1)),
        };

        var statement = FinancialStatementGenerator.Generate(transactions, _userId, null, _logId);
        statement.TotalIncome.Should().Be(50_000m);

        // Add more transactions and regenerate
        var updatedTransactions = new List<TransactionRecord>
        {
            CreateRecord("SALARY", 50_000m, TransactionType.Credit, "Salary Income",
                new DateOnly(2026, 1, 1)),
            CreateRecord("BONUS", 25_000m, TransactionType.Credit, "Salary Income",
                new DateOnly(2026, 1, 15)),
        };

        FinancialStatementGenerator.Regenerate(statement, updatedTransactions);

        statement.TotalIncome.Should().Be(75_000m);
        statement.TransactionCount.Should().Be(2);
    }

    [Fact]
    public void Regenerate_WithEmptyList_ZerosOutStatement()
    {
        var transactions = new List<TransactionRecord>
        {
            CreateRecord("SALARY", 50_000m, TransactionType.Credit, "Salary Income",
                new DateOnly(2026, 1, 1)),
        };

        var statement = FinancialStatementGenerator.Generate(transactions, _userId, null, _logId);

        FinancialStatementGenerator.Regenerate(statement, []);

        statement.TotalIncome.Should().Be(0);
        statement.TotalExpenses.Should().Be(0);
        statement.TransactionCount.Should().Be(0);
        statement.IncomeStabilityScore.Should().BeNull();
        statement.PeriodStart.Should().Be(default);
        statement.PeriodEnd.Should().Be(default);
    }

    // ── Generate — Recurring Expenses ─────────────────────────────────────────

    [Fact]
    public void Generate_SumsRecurringExpenses()
    {
        var recurringRent = CreateRecord("RENT", 15_000m, TransactionType.Debit, "Rent",
            new DateOnly(2026, 1, 1));
        recurringRent.IsRecurring = true;

        var oneTimeShop = CreateRecord("AMAZON", 3_000m, TransactionType.Debit, "Shopping",
            new DateOnly(2026, 1, 10));

        var transactions = new List<TransactionRecord> { recurringRent, oneTimeShop };
        var statement = FinancialStatementGenerator.Generate(transactions, _userId, null, _logId);

        statement.RecurringExpenseTotal.Should().Be(15_000m);
    }

    // ── Generate — Zero-Income Month in Stability Score ───────────────────────

    [Fact]
    public void Generate_WithZeroIncomeMonth_IncludesItInStabilityScore()
    {
        // 4-month period (Jan-Apr), but Feb has zero income (only an expense)
        var transactions = new List<TransactionRecord>
        {
            CreateRecord("SALARY", 50_000m, TransactionType.Credit, "Salary Income",
                new DateOnly(2026, 1, 1)),
            CreateRecord("EXPENSE", 5_000m, TransactionType.Debit, "Other",
                new DateOnly(2026, 2, 15)),
            CreateRecord("SALARY", 50_000m, TransactionType.Credit, "Salary Income",
                new DateOnly(2026, 3, 1)),
            CreateRecord("SALARY", 50_000m, TransactionType.Credit, "Salary Income",
                new DateOnly(2026, 4, 1)),
        };

        var statement = FinancialStatementGenerator.Generate(transactions, _userId, null, _logId);

        // 4 months: [50000, 0, 50000, 50000] — Feb = 0 must be included
        // This gives a lower score than [50000, 50000, 50000] would
        statement.IncomeStabilityScore.Should().NotBeNull();
        statement.IncomeStabilityScore.Should().BeLessThan(100m);
    }

    [Fact]
    public void Generate_WithAllZeroIncomeMonths_StabilityScoreIsZero()
    {
        // 3-month period of only expenses, no income at all
        var transactions = new List<TransactionRecord>
        {
            CreateRecord("EXPENSE", 5_000m, TransactionType.Debit, "Other",
                new DateOnly(2026, 1, 1)),
            CreateRecord("EXPENSE", 3_000m, TransactionType.Debit, "Other",
                new DateOnly(2026, 2, 1)),
            CreateRecord("EXPENSE", 4_000m, TransactionType.Debit, "Other",
                new DateOnly(2026, 3, 1)),
        };

        var statement = FinancialStatementGenerator.Generate(transactions, _userId, null, _logId);

        // 3 months with [0, 0, 0] income → mean ≈ 0 → score = 0
        statement.IncomeStabilityScore.Should().Be(0m);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private TransactionRecord CreateRecord(
        string description,
        decimal amount,
        TransactionType type,
        string category,
        DateOnly date)
    {
        return new TransactionRecord
        {
            TransactionLogId = _logId,
            RowNumber = 1,
            TransactionDate = date,
            Description = description,
            Amount = amount,
            TransactionType = type,
            Category = category,
        };
    }
}
