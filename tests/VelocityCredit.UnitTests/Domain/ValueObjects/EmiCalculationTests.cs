using VelocityCredit.Domain.ValueObjects;
using FluentAssertions;
using Xunit;

namespace VelocityCredit.UnitTests.Domain.ValueObjects;

/// <summary>
/// Tests for the EMI calculation formula.
/// Formula: EMI = P × r × (1+r)^n / ((1+r)^n - 1)
/// where r = AnnualRate / 12 / 100 and n = TenureMonths.
/// All expected values verified against standard financial calculators.
/// </summary>
[Trait("Category", "Unit")]
[Trait("Feature", "Lending")]
[Trait("Entity", "EmiCalculation")]
public class EmiCalculationTests
{
    // ── Happy path — known values ─────────────────────────────────────────────

    [Theory]
    [InlineData(100_000, 12.0, 12, 8_885)]   // ₹1L @ 12% × 12mo → EMI ≈ ₹8,885
    [InlineData(500_000, 10.5, 60, 10_747)]  // ₹5L @ 10.5% × 60mo → EMI ≈ ₹10,747
    [InlineData(10_000, 15.0, 6, 1_740)]     // ₹10K @ 15% × 6mo → EMI ≈ ₹1,740
    public void Calculate_WithStandardInputs_ReturnsExpectedEmi(
        decimal principal, decimal rate, int tenure, decimal expectedEmiApprox)
    {
        var result = EmiCalculation.Calculate(principal, rate, tenure);

        // Allow ±2 rupees tolerance for rounding differences
        result.EmiAmount.Should().BeApproximately(expectedEmiApprox, 2m);
    }

    [Fact]
    public void Calculate_TotalPayable_EqualsEmiTimesMonths()
    {
        var result = EmiCalculation.Calculate(100_000m, 12m, 12);

        // Total payable should be ≈ EMI × tenure (within ±1 due to rounding)
        var expected = result.EmiAmount * 12;
        result.TotalPayable.Should().BeApproximately(expected, 1m);
    }

    [Fact]
    public void Calculate_TotalInterest_EqualsTotalPayableMinusPrincipal()
    {
        var result = EmiCalculation.Calculate(100_000m, 12m, 12);

        result.TotalInterest.Should().Be(result.TotalPayable - result.PrincipalAmount);
    }

    [Fact]
    public void Calculate_WithZeroInterestRate_DividesPrincipalEqually()
    {
        var result = EmiCalculation.Calculate(12_000m, 0m, 12);

        result.EmiAmount.Should().Be(1_000m);
        result.TotalInterest.Should().Be(0m);
        result.TotalPayable.Should().Be(12_000m);
    }

    [Fact]
    public void Calculate_WithSingleMonth_EmiEqualsPrincipalPlusOneMonthInterest()
    {
        // 1 month: EMI = principal + (principal × r)
        var result = EmiCalculation.Calculate(10_000m, 12m, 1);

        decimal expectedEmi = 10_000m + (10_000m * 12m / 12m / 100m);
        result.EmiAmount.Should().BeApproximately(expectedEmi, 0.01m);
    }

    [Fact]
    public void Calculate_RecordProperties_ArePreserved()
    {
        var result = EmiCalculation.Calculate(100_000m, 12m, 12);

        result.PrincipalAmount.Should().Be(100_000m);
        result.InterestRatePerAnnum.Should().Be(12m);
        result.TenureMonths.Should().Be(12);
    }

    // ── Guard clauses ─────────────────────────────────────────────────────────

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-100_000)]
    public void Calculate_WhenPrincipalNotPositive_ThrowsArgumentOutOfRange(decimal principal)
    {
        var act = () => EmiCalculation.Calculate(principal, 12m, 12);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(-5)]
    public void Calculate_WhenNegativeInterestRate_ThrowsArgumentOutOfRange(decimal rate)
    {
        var act = () => EmiCalculation.Calculate(100_000m, rate, 12);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Calculate_WhenTenureIsZeroOrNegative_ThrowsArgumentOutOfRange(int tenure)
    {
        var act = () => EmiCalculation.Calculate(100_000m, 12m, tenure);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    // ── Decimal precision (no float drift) ───────────────────────────────────

    [Fact]
    public void Calculate_IsIdempotent_SameInputsProduceSameOutput()
    {
        // If float arithmetic crept in, repeated calculations might drift
        var result1 = EmiCalculation.Calculate(100_000m, 12m, 12);
        var result2 = EmiCalculation.Calculate(100_000m, 12m, 12);

        result1.EmiAmount.Should().Be(result2.EmiAmount,
            "decimal arithmetic must be deterministic");
    }

    [Fact]
    public void Calculate_LargeAmount_DoesNotOverflow()
    {
        // ₹25L personal loan — within decimal range
        var result = EmiCalculation.Calculate(2_500_000m, 14m, 84);

        result.EmiAmount.Should().BeGreaterThan(0m);
        result.TotalPayable.Should().BeGreaterThan(2_500_000m);
    }
}
