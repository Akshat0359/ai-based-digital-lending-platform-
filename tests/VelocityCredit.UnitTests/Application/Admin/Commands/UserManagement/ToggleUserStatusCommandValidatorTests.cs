using FluentValidation.TestHelper;
using VelocityCredit.Application.Admin.Commands.UserManagement;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Admin.Commands.UserManagement;

[Trait("Category", "Unit")]
[Trait("Feature", "Validators")]
public class ToggleUserStatusCommandValidatorTests
{
    private readonly ToggleUserStatusCommandValidator _sut = new();

    private static ToggleUserStatusCommand ValidCommand() => new(
        UserId: Guid.NewGuid(),
        IsActive: false,
        Reason: "User requested account deactivation");

    [Fact]
    public void Validate_ValidCommand_IsValid()
    {
        _sut.TestValidate(ValidCommand()).ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validate_EmptyUserId_HasError()
    {
        var cmd = ValidCommand() with { UserId = Guid.Empty };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.UserId);
    }

    [Fact]
    public void Validate_EmptyReason_HasError()
    {
        var cmd = ValidCommand() with { Reason = string.Empty };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.Reason);
    }

    [Fact]
    public void Validate_ReasonTooLong_HasError()
    {
        var cmd = ValidCommand() with { Reason = new string('x', 1001) };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.Reason);
    }
}
