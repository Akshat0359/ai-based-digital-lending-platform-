using FluentValidation.TestHelper;
using VelocityCredit.Application.Lending.Queries.LoanProduct;
using VelocityCredit.Application.Lending.Validators;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Lending.Validators;

[Trait("Category", "Unit")]
[Trait("Feature", "Validators")]
public class CalculateEmiQueryValidatorTests
{
    private readonly CalculateEmiQueryValidator _sut = new();

    private static CalculateEmiQuery ValidQuery() => new(
        Principal: 100_000m,
        InterestRatePerAnnum: 12m,
        TenureMonths: 24);

    // ── Principal ─────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-50_000)]
    public void Principal_ZeroOrNegative_HasValidationError(decimal principal)
    {
        var query = ValidQuery() with { Principal = principal };
        _sut.TestValidate(query).ShouldHaveValidationErrorFor(x => x.Principal);
    }

    [Fact]
    public void Principal_ExceedsMaximum_HasValidationError()
    {
        var query = ValidQuery() with { Principal = 100_000_001m };
        _sut.TestValidate(query).ShouldHaveValidationErrorFor(x => x.Principal);
    }

    [Fact]
    public void Principal_AtMaximum_NoValidationError()
    {
        var query = ValidQuery() with { Principal = 100_000_000m };
        _sut.TestValidate(query).ShouldNotHaveValidationErrorFor(x => x.Principal);
    }

    [Fact]
    public void Principal_PositiveWithinBounds_NoValidationError()
    {
        var query = ValidQuery() with { Principal = 500_000m };
        _sut.TestValidate(query).ShouldNotHaveValidationErrorFor(x => x.Principal);
    }

    // ── InterestRatePerAnnum ──────────────────────────────────────────────────

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-10)]
    public void InterestRate_ZeroOrNegative_HasValidationError(decimal rate)
    {
        var query = ValidQuery() with { InterestRatePerAnnum = rate };
        _sut.TestValidate(query).ShouldHaveValidationErrorFor(x => x.InterestRatePerAnnum);
    }

    [Fact]
    public void InterestRate_ExceedsMaximum_HasValidationError()
    {
        var query = ValidQuery() with { InterestRatePerAnnum = 100.01m };
        _sut.TestValidate(query).ShouldHaveValidationErrorFor(x => x.InterestRatePerAnnum);
    }

    [Fact]
    public void InterestRate_AtMaximum_NoValidationError()
    {
        var query = ValidQuery() with { InterestRatePerAnnum = 100m };
        _sut.TestValidate(query).ShouldNotHaveValidationErrorFor(x => x.InterestRatePerAnnum);
    }

    [Theory]
    [InlineData(0.1)]
    [InlineData(8.5)]
    [InlineData(36)]
    public void InterestRate_ValidRange_NoValidationError(double rate)
    {
        var query = ValidQuery() with { InterestRatePerAnnum = (decimal)rate };
        _sut.TestValidate(query).ShouldNotHaveValidationErrorFor(x => x.InterestRatePerAnnum);
    }

    // ── TenureMonths ──────────────────────────────────────────────────────────

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-12)]
    public void TenureMonths_ZeroOrNegative_HasValidationError(int tenure)
    {
        var query = ValidQuery() with { TenureMonths = tenure };
        _sut.TestValidate(query).ShouldHaveValidationErrorFor(x => x.TenureMonths);
    }

    [Fact]
    public void TenureMonths_ExceedsMaximum_HasValidationError()
    {
        var query = ValidQuery() with { TenureMonths = 361 };
        _sut.TestValidate(query).ShouldHaveValidationErrorFor(x => x.TenureMonths);
    }

    [Fact]
    public void TenureMonths_AtMaximum_NoValidationError()
    {
        var query = ValidQuery() with { TenureMonths = 360 };
        _sut.TestValidate(query).ShouldNotHaveValidationErrorFor(x => x.TenureMonths);
    }

    [Fact]
    public void TenureMonths_AtMinimum_NoValidationError()
    {
        var query = ValidQuery() with { TenureMonths = 1 };
        _sut.TestValidate(query).ShouldNotHaveValidationErrorFor(x => x.TenureMonths);
    }

    // ── Full valid query ──────────────────────────────────────────────────────

    [Fact]
    public void FullValidQuery_NoValidationErrors()
    {
        _sut.TestValidate(ValidQuery()).ShouldNotHaveAnyValidationErrors();
    }
}
