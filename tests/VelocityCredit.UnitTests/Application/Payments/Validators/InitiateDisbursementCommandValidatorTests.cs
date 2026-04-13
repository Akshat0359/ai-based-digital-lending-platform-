using FluentValidation.TestHelper;
using VelocityCredit.Application.Payments.Commands;
using VelocityCredit.Application.Payments.Validators;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Payments.Validators;

[Trait("Category", "Unit")]
[Trait("Feature", "Validators")]
public class InitiateDisbursementCommandValidatorTests
{
    private readonly InitiateDisbursementCommandValidator _sut = new();

    private static InitiateDisbursementCommand ValidCommand() => new(
        LoanId: Guid.NewGuid(),
        BeneficiaryName: "Rajesh Kumar",
        BeneficiaryAccountNumber: "123456789012",
        BeneficiaryIfsc: "HDFC0001234");

    [Fact]
    public void LoanId_Empty_HasValidationError()
    {
        var cmd = ValidCommand() with { LoanId = Guid.Empty };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.LoanId);
    }

    // ── IFSC ──────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void BeneficiaryIfsc_Empty_HasValidationError(string? ifsc)
    {
        var cmd = ValidCommand() with { BeneficiaryIfsc = ifsc! };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.BeneficiaryIfsc);
    }

    [Theory]
    [InlineData("HDFC1001234")]   // 5th char must be 0
    [InlineData("HDC0001234")]    // Only 3 letters
    [InlineData("HDFC000123")]    // Too short
    [InlineData("HDFC00012345")]  // Too long
    [InlineData("hdfc0001234")]   // Lowercase
    public void BeneficiaryIfsc_InvalidFormat_HasValidationError(string ifsc)
    {
        var cmd = ValidCommand() with { BeneficiaryIfsc = ifsc };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.BeneficiaryIfsc);
    }

    [Theory]
    [InlineData("HDFC0001234")]
    [InlineData("SBIN0000001")]
    [InlineData("ICIC0006789")]
    [InlineData("UTIB0ABCDEF")]
    public void BeneficiaryIfsc_Valid_NoValidationError(string ifsc)
    {
        var cmd = ValidCommand() with { BeneficiaryIfsc = ifsc };
        _sut.TestValidate(cmd).ShouldNotHaveValidationErrorFor(x => x.BeneficiaryIfsc);
    }

    // ── Account Number ────────────────────────────────────────────────────────

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void BeneficiaryAccountNumber_Empty_HasValidationError(string? acct)
    {
        var cmd = ValidCommand() with { BeneficiaryAccountNumber = acct! };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.BeneficiaryAccountNumber);
    }

    [Theory]
    [InlineData("12345678")]           // Too short (8 digits)
    [InlineData("1234567890123456789")] // Too long (19 digits)
    [InlineData("12345678A")]          // Contains letter
    public void BeneficiaryAccountNumber_InvalidFormat_HasValidationError(string acct)
    {
        var cmd = ValidCommand() with { BeneficiaryAccountNumber = acct };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.BeneficiaryAccountNumber);
    }

    [Theory]
    [InlineData("123456789")]           // 9 digits
    [InlineData("123456789012345678")]  // 18 digits
    public void BeneficiaryAccountNumber_Valid_NoValidationError(string acct)
    {
        var cmd = ValidCommand() with { BeneficiaryAccountNumber = acct };
        _sut.TestValidate(cmd).ShouldNotHaveValidationErrorFor(x => x.BeneficiaryAccountNumber);
    }

    // ── Beneficiary Name ──────────────────────────────────────────────────────

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void BeneficiaryName_Empty_HasValidationError(string? name)
    {
        var cmd = ValidCommand() with { BeneficiaryName = name! };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.BeneficiaryName);
    }

    [Fact]
    public void BeneficiaryName_ExceedsMaxLength_HasValidationError()
    {
        var cmd = ValidCommand() with { BeneficiaryName = new string('x', 201) };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.BeneficiaryName);
    }

    [Fact]
    public void FullValidCommand_NoValidationErrors()
    {
        _sut.TestValidate(ValidCommand()).ShouldNotHaveAnyValidationErrors();
    }
}
