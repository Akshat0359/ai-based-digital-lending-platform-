using FluentValidation.TestHelper;
using VelocityCredit.Application.Analytics.Commands;
using VelocityCredit.Application.Analytics.Validators;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Analytics.Validators;

[Trait("Category", "Unit")]
[Trait("Feature", "Validators")]
public class OverrideCategoryCommandValidatorTests
{
    private readonly OverrideCategoryCommandValidator _sut = new();

    private static OverrideCategoryCommand ValidCommand() => new(
        TransactionRecordId: Guid.NewGuid(),
        NewCategory: "Groceries & Essentials");

    [Fact]
    public void TransactionRecordId_Empty_HasValidationError()
    {
        var cmd = ValidCommand() with { TransactionRecordId = Guid.Empty };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.TransactionRecordId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void NewCategory_Empty_HasValidationError(string? category)
    {
        var cmd = ValidCommand() with { NewCategory = category! };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.NewCategory);
    }

    [Fact]
    public void NewCategory_ExceedsMaxLength_HasValidationError()
    {
        var cmd = ValidCommand() with { NewCategory = new string('x', 51) };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.NewCategory);
    }

    [Fact]
    public void NewCategory_UnknownCategory_HasValidationError()
    {
        var cmd = ValidCommand() with { NewCategory = "FoodDelivery" };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.NewCategory);
    }

    [Theory]
    [InlineData("Salary / Wages")]
    [InlineData("Groceries & Essentials")]
    [InlineData("EMI / Loan Repayment")]
    [InlineData("Transfer (Inter-Account)")]
    [InlineData("Other Income")]
    public void NewCategory_KnownCategory_NoValidationError(string category)
    {
        var cmd = ValidCommand() with { NewCategory = category };
        _sut.TestValidate(cmd).ShouldNotHaveValidationErrorFor(x => x.NewCategory);
    }

    [Fact]
    public void NewCategory_KnownCategory_CaseInsensitive_NoValidationError()
    {
        var cmd = ValidCommand() with { NewCategory = "groceries & essentials" };
        _sut.TestValidate(cmd).ShouldNotHaveValidationErrorFor(x => x.NewCategory);
    }

    [Fact]
    public void FullValidCommand_NoValidationErrors()
    {
        _sut.TestValidate(ValidCommand()).ShouldNotHaveAnyValidationErrors();
    }
}
