using FluentValidation.TestHelper;
using VelocityCredit.Application.Payments.Commands;
using VelocityCredit.Application.Payments.Validators;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Payments.Validators;

[Trait("Category", "Unit")]
[Trait("Feature", "Validators")]
public class VerifyPaymentCommandValidatorTests
{
    private readonly VerifyPaymentCommandValidator _sut = new();

    private static VerifyPaymentCommand ValidCommand() => new(
        RazorpayOrderId: "order_abc123",
        RazorpayPaymentId: "pay_xyz456",
        RazorpaySignature: "sig_deadbeef");

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void RazorpayOrderId_Empty_HasValidationError(string? orderId)
    {
        var cmd = ValidCommand() with { RazorpayOrderId = orderId! };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.RazorpayOrderId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void RazorpayPaymentId_Empty_HasValidationError(string? paymentId)
    {
        var cmd = ValidCommand() with { RazorpayPaymentId = paymentId! };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.RazorpayPaymentId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void RazorpaySignature_Empty_HasValidationError(string? sig)
    {
        var cmd = ValidCommand() with { RazorpaySignature = sig! };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.RazorpaySignature);
    }

    [Fact]
    public void FullValidCommand_NoValidationErrors()
    {
        _sut.TestValidate(ValidCommand()).ShouldNotHaveAnyValidationErrors();
    }
}
