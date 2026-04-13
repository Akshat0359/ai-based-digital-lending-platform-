using FluentValidation.TestHelper;
using VelocityCredit.Application.Payments.Commands;
using VelocityCredit.Application.Payments.Validators;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Payments.Validators;

[Trait("Category", "Unit")]
[Trait("Feature", "Validators")]
public class CreatePaymentOrderCommandValidatorTests
{
    private readonly CreatePaymentOrderCommandValidator _sut = new();

    private static CreatePaymentOrderCommand ValidCommand() => new(
        LoanId: Guid.NewGuid(),
        EmiId: Guid.NewGuid(),
        Amount: 5_000m);

    [Fact]
    public void LoanId_Empty_HasValidationError()
    {
        var cmd = ValidCommand() with { LoanId = Guid.Empty };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.LoanId);
    }

    [Fact]
    public void EmiId_Empty_HasValidationError()
    {
        var cmd = ValidCommand() with { EmiId = Guid.Empty };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.EmiId);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-1000)]
    public void Amount_ZeroOrNegative_HasValidationError(decimal amount)
    {
        var cmd = ValidCommand() with { Amount = amount };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.Amount);
    }

    [Fact]
    public void FullValidCommand_NoValidationErrors()
    {
        _sut.TestValidate(ValidCommand()).ShouldNotHaveAnyValidationErrors();
    }
}
