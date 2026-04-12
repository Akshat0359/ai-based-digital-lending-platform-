using FluentValidation.TestHelper;
using VelocityCredit.Application.Lending.Commands.LoanApplication;
using VelocityCredit.Application.Lending.Validators;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Lending.Validators;

[Trait("Category", "Unit")]
[Trait("Feature", "Validators")]
public class CreateLoanApplicationCommandValidatorTests
{
    private readonly CreateLoanApplicationCommandValidator _sut = new();

    private static CreateLoanApplicationCommand ValidCommand() => new(
        LoanProductId: Guid.NewGuid(),
        RequestedAmount: 100_000m,
        RequestedTenureMonths: 24,
        Purpose: "Home renovation");

    // ── LoanProductId ─────────────────────────────────────────────────────────

    [Fact]
    public void LoanProductId_Empty_HasValidationError()
    {
        var cmd = ValidCommand() with { LoanProductId = Guid.Empty };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.LoanProductId);
    }

    [Fact]
    public void LoanProductId_Valid_NoValidationError()
    {
        var cmd = ValidCommand();
        _sut.TestValidate(cmd).ShouldNotHaveValidationErrorFor(x => x.LoanProductId);
    }

    // ── RequestedAmount ───────────────────────────────────────────────────────

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-1000)]
    public void RequestedAmount_ZeroOrNegative_HasValidationError(decimal amount)
    {
        var cmd = ValidCommand() with { RequestedAmount = amount };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.RequestedAmount);
    }

    [Fact]
    public void RequestedAmount_ExceedsMaximum_HasValidationError()
    {
        var cmd = ValidCommand() with { RequestedAmount = 100_000_001m };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.RequestedAmount);
    }

    [Fact]
    public void RequestedAmount_AtMaximum_NoValidationError()
    {
        var cmd = ValidCommand() with { RequestedAmount = 100_000_000m };
        _sut.TestValidate(cmd).ShouldNotHaveValidationErrorFor(x => x.RequestedAmount);
    }

    [Fact]
    public void RequestedAmount_PositiveWithinBounds_NoValidationError()
    {
        var cmd = ValidCommand() with { RequestedAmount = 50_000m };
        _sut.TestValidate(cmd).ShouldNotHaveValidationErrorFor(x => x.RequestedAmount);
    }

    // ── RequestedTenureMonths ─────────────────────────────────────────────────

    [Theory]
    [InlineData(0)]
    [InlineData(-6)]
    public void RequestedTenureMonths_ZeroOrNegative_HasValidationError(int tenure)
    {
        var cmd = ValidCommand() with { RequestedTenureMonths = tenure };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.RequestedTenureMonths);
    }

    [Fact]
    public void RequestedTenureMonths_ExceedsMaximum_HasValidationError()
    {
        var cmd = ValidCommand() with { RequestedTenureMonths = 361 };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.RequestedTenureMonths);
    }

    [Fact]
    public void RequestedTenureMonths_AtMaximum_NoValidationError()
    {
        var cmd = ValidCommand() with { RequestedTenureMonths = 360 };
        _sut.TestValidate(cmd).ShouldNotHaveValidationErrorFor(x => x.RequestedTenureMonths);
    }

    [Fact]
    public void RequestedTenureMonths_ValidRange_NoValidationError()
    {
        var cmd = ValidCommand() with { RequestedTenureMonths = 12 };
        _sut.TestValidate(cmd).ShouldNotHaveValidationErrorFor(x => x.RequestedTenureMonths);
    }

    // ── Purpose ───────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Purpose_NullOrWhiteSpace_HasValidationError(string? purpose)
    {
        var cmd = ValidCommand() with { Purpose = purpose! };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.Purpose);
    }

    [Fact]
    public void Purpose_ExceedsMaxLength_HasValidationError()
    {
        var cmd = ValidCommand() with { Purpose = new string('x', 501) };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.Purpose);
    }

    [Fact]
    public void Purpose_AtMaxLength_NoValidationError()
    {
        var cmd = ValidCommand() with { Purpose = new string('x', 500) };
        _sut.TestValidate(cmd).ShouldNotHaveValidationErrorFor(x => x.Purpose);
    }

    // ── Full valid command ────────────────────────────────────────────────────

    [Fact]
    public void FullValidCommand_NoValidationErrors()
    {
        _sut.TestValidate(ValidCommand()).ShouldNotHaveAnyValidationErrors();
    }
}
