using FluentValidation.TestHelper;
using VelocityCredit.Application.Payments.Commands;
using VelocityCredit.Application.Payments.Validators;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Payments.Validators;

[Trait("Category", "Unit")]
[Trait("Feature", "Validators")]
public class InitiateRefundCommandValidatorTests
{
    private readonly InitiateRefundCommandValidator _sut = new();

    private static InitiateRefundCommand ValidCommand() => new(
        PaymentId: Guid.NewGuid(),
        Amount: 1_000m,
        Reason: "Customer requested refund");

    [Fact]
    public void PaymentId_Empty_HasValidationError()
    {
        var cmd = ValidCommand() with { PaymentId = Guid.Empty };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.PaymentId);
    }

    [Fact]
    public void Amount_Zero_WhenPresent_HasValidationError()
    {
        var cmd = ValidCommand() with { Amount = 0m };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.Amount);
    }

    [Fact]
    public void Amount_Negative_WhenPresent_HasValidationError()
    {
        var cmd = ValidCommand() with { Amount = -100m };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.Amount);
    }

    [Fact]
    public void Amount_Null_NoValidationError()
    {
        var cmd = ValidCommand() with { Amount = null };
        _sut.TestValidate(cmd).ShouldNotHaveValidationErrorFor(x => x.Amount);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Reason_Empty_HasValidationError(string? reason)
    {
        var cmd = ValidCommand() with { Reason = reason! };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.Reason);
    }

    [Fact]
    public void Reason_ExceedsMaxLength_HasValidationError()
    {
        var cmd = ValidCommand() with { Reason = new string('x', 501) };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.Reason);
    }

    [Fact]
    public void FullValidCommand_NoValidationErrors()
    {
        _sut.TestValidate(ValidCommand()).ShouldNotHaveAnyValidationErrors();
    }
}
