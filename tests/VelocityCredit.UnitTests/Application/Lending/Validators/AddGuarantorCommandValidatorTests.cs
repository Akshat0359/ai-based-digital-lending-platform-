using FluentValidation.TestHelper;
using VelocityCredit.Application.Lending.Commands.Guarantor;
using VelocityCredit.Application.Lending.Validators;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Lending.Validators;

[Trait("Category", "Unit")]
[Trait("Feature", "Validators")]
public class AddGuarantorCommandValidatorTests
{
    private readonly AddGuarantorCommandValidator _sut = new();

    private static AddGuarantorCommand ValidCommand() => new(
        ApplicationId: Guid.NewGuid(),
        Name: "Priya Sharma",
        Relationship: "Spouse",
        PhoneNumber: "9876543210",
        Email: "priya@example.com",
        PanNumber: "ABCPS1234E",
        EmploymentType: null,
        MonthlyIncome: 40_000m,
        DocumentId: null);


    // ── ApplicationId ─────────────────────────────────────────────────────────

    [Fact]
    public void ApplicationId_Empty_HasValidationError()
    {
        var cmd = ValidCommand() with { ApplicationId = Guid.Empty };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.ApplicationId);
    }

    [Fact]
    public void ApplicationId_Valid_NoValidationError()
    {
        _sut.TestValidate(ValidCommand()).ShouldNotHaveValidationErrorFor(x => x.ApplicationId);
    }

    // ── Name ──────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Name_NullOrWhiteSpace_HasValidationError(string? name)
    {
        var cmd = ValidCommand() with { Name = name! };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.Name);
    }

    [Fact]
    public void Name_ExceedsMaxLength_HasValidationError()
    {
        var cmd = ValidCommand() with { Name = new string('A', 201) };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.Name);
    }

    [Fact]
    public void Name_AtMaxLength_NoValidationError()
    {
        var cmd = ValidCommand() with { Name = new string('A', 200) };
        _sut.TestValidate(cmd).ShouldNotHaveValidationErrorFor(x => x.Name);
    }

    // ── Relationship ──────────────────────────────────────────────────────────

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Relationship_NullOrEmpty_HasValidationError(string? relationship)
    {
        var cmd = ValidCommand() with { Relationship = relationship! };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.Relationship);
    }

    [Fact]
    public void Relationship_ExceedsMaxLength_HasValidationError()
    {
        var cmd = ValidCommand() with { Relationship = new string('R', 101) };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.Relationship);
    }

    // ── PhoneNumber ───────────────────────────────────────────────────────────

    [Theory]
    [InlineData("")]
    [InlineData("12345")]          // too short
    [InlineData("1234567890")]     // starts with 1 (not 6-9)
    [InlineData("5876543210")]     // starts with 5
    [InlineData("98765432100")]    // 11 digits
    [InlineData("987654321A")]     // contains letter
    public void PhoneNumber_Invalid_HasValidationError(string phone)
    {
        var cmd = ValidCommand() with { PhoneNumber = phone };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.PhoneNumber);
    }

    [Theory]
    [InlineData("9876543210")]
    [InlineData("8765432109")]
    [InlineData("7654321098")]
    [InlineData("6543210987")]
    public void PhoneNumber_ValidIndianMobile_NoValidationError(string phone)
    {
        var cmd = ValidCommand() with { PhoneNumber = phone };
        _sut.TestValidate(cmd).ShouldNotHaveValidationErrorFor(x => x.PhoneNumber);
    }

    // ── Email (optional) ──────────────────────────────────────────────────────

    [Fact]
    public void Email_WhenNull_NoValidationError()
    {
        var cmd = ValidCommand() with { Email = null };
        _sut.TestValidate(cmd).ShouldNotHaveValidationErrorFor(x => x.Email);
    }

    [Theory]
    [InlineData("notanemail")]
    [InlineData("missing@")]
    [InlineData("@nodomain.com")]
    public void Email_WhenInvalidFormat_HasValidationError(string email)
    {
        var cmd = ValidCommand() with { Email = email };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.Email);
    }

    [Fact]
    public void Email_WhenValidFormat_NoValidationError()
    {
        var cmd = ValidCommand() with { Email = "valid@example.com" };
        _sut.TestValidate(cmd).ShouldNotHaveValidationErrorFor(x => x.Email);
    }

    // ── PanNumber (optional) ──────────────────────────────────────────────────

    [Fact]
    public void PanNumber_WhenNull_NoValidationError()
    {
        var cmd = ValidCommand() with { PanNumber = null };
        _sut.TestValidate(cmd).ShouldNotHaveValidationErrorFor(x => x.PanNumber);
    }

    [Theory]
    [InlineData("ABCD12345E")]  // 4 letters start
    [InlineData("abcps1234e")]  // lowercase
    [InlineData("ABCPS12345")]  // no trailing letter
    [InlineData("1BCPS1234E")]  // starts with digit
    [InlineData("ABCPS1234")]   // too short
    public void PanNumber_WhenInvalidFormat_HasValidationError(string pan)
    {
        var cmd = ValidCommand() with { PanNumber = pan };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.PanNumber);
    }

    [Theory]
    [InlineData("ABCPS1234E")]
    [InlineData("ZZZZZ9999Z")]
    public void PanNumber_WhenValidFormat_NoValidationError(string pan)
    {
        var cmd = ValidCommand() with { PanNumber = pan };
        _sut.TestValidate(cmd).ShouldNotHaveValidationErrorFor(x => x.PanNumber);
    }

    // ── MonthlyIncome (optional) ──────────────────────────────────────────────

    [Theory]
    [InlineData(0)]
    [InlineData(-100)]
    public void MonthlyIncome_WhenProvidedAndZeroOrNegative_HasValidationError(decimal income)
    {
        var cmd = ValidCommand() with { MonthlyIncome = income };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.MonthlyIncome);
    }

    [Fact]
    public void MonthlyIncome_WhenNull_NoValidationError()
    {
        var cmd = ValidCommand() with { MonthlyIncome = null };
        _sut.TestValidate(cmd).ShouldNotHaveValidationErrorFor(x => x.MonthlyIncome);
    }

    [Fact]
    public void MonthlyIncome_WhenPositive_NoValidationError()
    {
        var cmd = ValidCommand() with { MonthlyIncome = 50_000m };
        _sut.TestValidate(cmd).ShouldNotHaveValidationErrorFor(x => x.MonthlyIncome);
    }

    // ── Full valid command ────────────────────────────────────────────────────

    [Fact]
    public void FullValidCommand_NoValidationErrors()
    {
        _sut.TestValidate(ValidCommand()).ShouldNotHaveAnyValidationErrors();
    }
}
