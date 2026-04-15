using VelocityCredit.Domain.Common;
using FluentAssertions;
using Xunit;

namespace VelocityCredit.UnitTests.Domain.ValueObjects;

[Trait("Category", "Unit")]
[Trait("Feature", "Common")]
[Trait("Entity", "DateRange")]
public class DateRangeTests
{
    // ── Constructor ───────────────────────────────────────────────────────────

    [Fact]
    public void Constructor_WithValidRange_SetsProperties()
    {
        var start = new DateOnly(2026, 1, 1);
        var end = new DateOnly(2026, 1, 31);

        var range = new DateRange(start, end);

        range.Start.Should().Be(start);
        range.End.Should().Be(end);
    }

    [Fact]
    public void Constructor_WithSameStartAndEnd_Succeeds()
    {
        var date = new DateOnly(2026, 3, 15);
        var range = new DateRange(date, date);

        range.Start.Should().Be(date);
        range.End.Should().Be(date);
        range.DurationDays.Should().Be(1);
    }

    [Fact]
    public void Constructor_WhenEndBeforeStart_ThrowsArgumentException()
    {
        var start = new DateOnly(2026, 3, 15);
        var end = new DateOnly(2026, 3, 10);

        var act = () => new DateRange(start, end);
        act.Should().Throw<ArgumentException>().WithMessage("*End date*after*");
    }

    // ── Contains ──────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(2026, 1, 1, true)]   // Start boundary
    [InlineData(2026, 1, 15, true)]  // Middle
    [InlineData(2026, 1, 31, true)]  // End boundary
    [InlineData(2025, 12, 31, false)] // Before
    [InlineData(2026, 2, 1, false)]  // After
    public void Contains_ReturnsCorrectResult(
        int year, int month, int day, bool expected)
    {
        var range = new DateRange(new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        range.Contains(new DateOnly(year, month, day)).Should().Be(expected);
    }

    // ── OverlapsWith ──────────────────────────────────────────────────────────

    [Fact]
    public void OverlapsWith_OverlappingRanges_ReturnsTrue()
    {
        var a = new DateRange(new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var b = new DateRange(new DateOnly(2026, 1, 15), new DateOnly(2026, 2, 15));

        a.OverlapsWith(b).Should().BeTrue();
        b.OverlapsWith(a).Should().BeTrue();
    }

    [Fact]
    public void OverlapsWith_AdjacentRanges_ReturnsTrue()
    {
        var a = new DateRange(new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var b = new DateRange(new DateOnly(2026, 1, 31), new DateOnly(2026, 2, 28));

        a.OverlapsWith(b).Should().BeTrue();
    }

    [Fact]
    public void OverlapsWith_NonOverlappingRanges_ReturnsFalse()
    {
        var a = new DateRange(new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var b = new DateRange(new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31));

        a.OverlapsWith(b).Should().BeFalse();
    }

    // ── DurationDays ──────────────────────────────────────────────────────────

    [Fact]
    public void DurationDays_ReturnsInclusiveCount()
    {
        var range = new DateRange(new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        range.DurationDays.Should().Be(31);
    }

    // ── Static Factory Methods ────────────────────────────────────────────────

    [Fact]
    public void ThisMonth_ReturnsCurrentMonthRange()
    {
        var range = DateRange.ThisMonth();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        range.Start.Should().Be(new DateOnly(today.Year, today.Month, 1));
        range.Contains(today).Should().BeTrue();
    }

    [Fact]
    public void ThisQuarter_ReturnsCurrentQuarterRange()
    {
        var range = DateRange.ThisQuarter();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        range.Contains(today).Should().BeTrue();
        range.DurationDays.Should().BeInRange(89, 92);
    }

    [Fact]
    public void ThisFinancialYear_ReturnsIndiaFYRange()
    {
        var range = DateRange.ThisFinancialYear();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        range.Contains(today).Should().BeTrue();
        range.Start.Month.Should().Be(4);
        range.Start.Day.Should().Be(1);
        range.End.Month.Should().Be(3);
        range.End.Day.Should().Be(31);
    }

    [Fact]
    public void ThisFinancialYear_InApril_StartsInSameYear()
    {
        // Current test — if today is April 2026, FY = April 2026 – March 2027
        var range = DateRange.ThisFinancialYear();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        if (today.Month >= 4)
        {
            range.Start.Year.Should().Be(today.Year);
            range.End.Year.Should().Be(today.Year + 1);
        }
        else
        {
            range.Start.Year.Should().Be(today.Year - 1);
            range.End.Year.Should().Be(today.Year);
        }
    }

    // ── Record equality ───────────────────────────────────────────────────────

    [Fact]
    public void Equality_SameValues_AreEqual()
    {
        var a = new DateRange(new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var b = new DateRange(new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));

        a.Should().Be(b);
    }

    [Fact]
    public void Equality_DifferentValues_AreNotEqual()
    {
        var a = new DateRange(new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var b = new DateRange(new DateOnly(2026, 2, 1), new DateOnly(2026, 2, 28));

        a.Should().NotBe(b);
    }
}
