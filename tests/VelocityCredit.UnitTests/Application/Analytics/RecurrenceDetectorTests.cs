using FluentAssertions;
using VelocityCredit.Application.Analytics;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Analytics;

[Trait("Category", "Unit")]
[Trait("Feature", "Analytics")]
public class RecurrenceDetectorTests
{
    private readonly RecurrenceDetector _sut = new();

    // ── Monthly recurrence ────────────────────────────────────────────────────

    [Fact]
    public void Detect_MonthlyPattern_ThreeTransactions_ReturnsMonthly()
    {
        var id1 = Guid.NewGuid();
        var id2 = Guid.NewGuid();
        var id3 = Guid.NewGuid();

        var transactions = new List<TransactionForDetection>
        {
            new(id1, "SALARY FROM ACME CORP", new DateOnly(2024, 1, 1)),
            new(id2, "SALARY FROM ACME CORP", new DateOnly(2024, 1, 30)),
            new(id3, "SALARY FROM ACME CORP", new DateOnly(2024, 3, 1)),
        };

        var results = _sut.Detect(transactions);

        results.Should().HaveCount(3);
        results.Should().AllSatisfy(r => r.Pattern.Should().Be("Monthly"));
    }

    [Fact]
    public void Detect_MonthlyPattern_WithVariation_29to31Days_ReturnsMonthly()
    {
        var transactions = new List<TransactionForDetection>
        {
            new(Guid.NewGuid(), "RENT PAYMENT", new DateOnly(2024, 1, 1)),
            new(Guid.NewGuid(), "RENT PAYMENT", new DateOnly(2024, 1, 30)),  // 29 days
            new(Guid.NewGuid(), "RENT PAYMENT", new DateOnly(2024, 3, 1)),   // 31 days
        };

        var results = _sut.Detect(transactions);

        results.Should().AllSatisfy(r => r.Pattern.Should().Be("Monthly"));
    }

    // ── Weekly recurrence ─────────────────────────────────────────────────────

    [Fact]
    public void Detect_WeeklyPattern_ReturnsWeekly()
    {
        var transactions = new List<TransactionForDetection>
        {
            new(Guid.NewGuid(), "SWIGGY ORDER", new DateOnly(2024, 1, 1)),
            new(Guid.NewGuid(), "SWIGGY ORDER", new DateOnly(2024, 1, 8)),   // 7 days
            new(Guid.NewGuid(), "SWIGGY ORDER", new DateOnly(2024, 1, 15)),  // 7 days
        };

        var results = _sut.Detect(transactions);

        results.Should().AllSatisfy(r => r.Pattern.Should().Be("Weekly"));
    }

    // ── Bi-weekly recurrence ──────────────────────────────────────────────────

    [Fact]
    public void Detect_BiWeeklyPattern_ReturnsBiWeekly()
    {
        var transactions = new List<TransactionForDetection>
        {
            new(Guid.NewGuid(), "CLEANING SERVICE", new DateOnly(2024, 1, 1)),
            new(Guid.NewGuid(), "CLEANING SERVICE", new DateOnly(2024, 1, 15)),  // 14 days
            new(Guid.NewGuid(), "CLEANING SERVICE", new DateOnly(2024, 1, 29)),  // 14 days
        };

        var results = _sut.Detect(transactions);

        results.Should().AllSatisfy(r => r.Pattern.Should().Be("Bi-Weekly"));
    }

    // ── Non-recurring ─────────────────────────────────────────────────────────

    [Fact]
    public void Detect_OnlyTwoTransactions_NoRecurrence()
    {
        // Need >= 2 intervals (3 transactions) for pattern detection
        var transactions = new List<TransactionForDetection>
        {
            new(Guid.NewGuid(), "AMAZON PURCHASE", new DateOnly(2024, 1, 1)),
            new(Guid.NewGuid(), "AMAZON PURCHASE", new DateOnly(2024, 2, 1)),
        };

        var results = _sut.Detect(transactions);

        results.Should().BeEmpty();
    }

    [Fact]
    public void Detect_IrregularIntervals_NoRecurrence()
    {
        var transactions = new List<TransactionForDetection>
        {
            new(Guid.NewGuid(), "RANDOM PURCHASE", new DateOnly(2024, 1, 1)),
            new(Guid.NewGuid(), "RANDOM PURCHASE", new DateOnly(2024, 1, 5)),   // 4 days
            new(Guid.NewGuid(), "RANDOM PURCHASE", new DateOnly(2024, 1, 25)),  // 20 days
        };

        var results = _sut.Detect(transactions);

        results.Should().BeEmpty();
    }

    [Fact]
    public void Detect_SingleTransaction_NoRecurrence()
    {
        var transactions = new List<TransactionForDetection>
        {
            new(Guid.NewGuid(), "ONE TIME PAYMENT", new DateOnly(2024, 1, 1)),
        };

        var results = _sut.Detect(transactions);

        results.Should().BeEmpty();
    }

    // ── Number normalization ──────────────────────────────────────────────────

    [Fact]
    public void Detect_NormalizesNumbers_GroupsTransactionsCorrectly()
    {
        // "SWIGGY ORDER 123" and "SWIGGY ORDER 456" should be grouped together
        var transactions = new List<TransactionForDetection>
        {
            new(Guid.NewGuid(), "SWIGGY ORDER 123", new DateOnly(2024, 1, 1)),
            new(Guid.NewGuid(), "SWIGGY ORDER 456", new DateOnly(2024, 1, 8)),
            new(Guid.NewGuid(), "SWIGGY ORDER 789", new DateOnly(2024, 1, 15)),
        };

        var results = _sut.Detect(transactions);

        results.Should().HaveCount(3);
        results.Should().AllSatisfy(r => r.Pattern.Should().Be("Weekly"));
    }

    // ── Empty input ───────────────────────────────────────────────────────────

    [Fact]
    public void Detect_EmptyList_ReturnsEmpty()
    {
        var results = _sut.Detect([]);

        results.Should().BeEmpty();
    }

    // ── Multiple groups ───────────────────────────────────────────────────────

    [Fact]
    public void Detect_MultipleGroups_DetectsEachSeparately()
    {
        var transactions = new List<TransactionForDetection>
        {
            // Monthly salary
            new(Guid.NewGuid(), "SALARY FROM ACME", new DateOnly(2024, 1, 1)),
            new(Guid.NewGuid(), "SALARY FROM ACME", new DateOnly(2024, 1, 31)),
            new(Guid.NewGuid(), "SALARY FROM ACME", new DateOnly(2024, 3, 1)),

            // Weekly groceries
            new(Guid.NewGuid(), "BIGBASKET ORDER", new DateOnly(2024, 1, 1)),
            new(Guid.NewGuid(), "BIGBASKET ORDER", new DateOnly(2024, 1, 8)),
            new(Guid.NewGuid(), "BIGBASKET ORDER", new DateOnly(2024, 1, 15)),

            // One-off (should not appear)
            new(Guid.NewGuid(), "RANDOM EXPENSE XYZ", new DateOnly(2024, 2, 15)),
        };

        var results = _sut.Detect(transactions);

        var monthly = results.Where(r => r.Pattern == "Monthly").ToList();
        var weekly = results.Where(r => r.Pattern == "Weekly").ToList();

        monthly.Should().HaveCount(3);
        weekly.Should().HaveCount(3);
    }
}
