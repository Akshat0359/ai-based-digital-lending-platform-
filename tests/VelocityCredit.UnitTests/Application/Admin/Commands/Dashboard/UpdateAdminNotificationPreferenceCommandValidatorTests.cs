using FluentValidation.TestHelper;
using VelocityCredit.Application.Admin.Commands.Dashboard;
using VelocityCredit.Domain.Enums;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Admin.Commands.Dashboard;

[Trait("Category", "Unit")]
[Trait("Feature", "Validators")]
public class UpdateAdminNotificationPreferenceCommandValidatorTests
{
    private readonly UpdateAdminNotificationPreferenceCommandValidator _sut = new();

    private static UpdateAdminNotificationPreferenceCommand ValidCommand() => new(
        AdminUserId: Guid.NewGuid(),
        NotifyOnHighRiskApplication: true,
        NotifyOnReconciliationMismatch: true,
        NotifyOnNpaThresholdBreach: false,
        NotifyOnModelPerformanceDrop: false,
        NotifyOnDisbursementFailure: true,
        NotifyOnAnomalyDetected: true,
        NpaThresholdPercent: 10m,
        ModelAccuracyThresholdPercent: 85m,
        AlertChannel: AdminAlertChannel.Email);

    [Fact]
    public void Validate_ValidCommand_IsValid()
    {
        _sut.TestValidate(ValidCommand()).ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validate_EmptyAdminUserId_HasError()
    {
        var cmd = ValidCommand() with { AdminUserId = Guid.Empty };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.AdminUserId);
    }

    [Fact]
    public void Validate_NpaThresholdNegative_HasError()
    {
        var cmd = ValidCommand() with { NpaThresholdPercent = -1m };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.NpaThresholdPercent);
    }

    [Fact]
    public void Validate_NpaThresholdOver100_HasError()
    {
        var cmd = ValidCommand() with { NpaThresholdPercent = 101m };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.NpaThresholdPercent);
    }

    [Fact]
    public void Validate_ModelAccuracyThresholdNegative_HasError()
    {
        var cmd = ValidCommand() with { ModelAccuracyThresholdPercent = -5m };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.ModelAccuracyThresholdPercent);
    }
}
