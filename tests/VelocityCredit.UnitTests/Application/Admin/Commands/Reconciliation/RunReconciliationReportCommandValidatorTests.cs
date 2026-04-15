using FluentAssertions;
using FluentValidation.TestHelper;
using VelocityCredit.Application.Admin.Commands.Reconciliation;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Admin.Commands.Reconciliation;

[Trait("Category", "Unit")]
[Trait("Feature", "Validators")]
public class RunReconciliationReportCommandValidatorTests
{
    private readonly RunReconciliationReportCommandValidator _sut = new();

    private static RunReconciliationReportCommand ValidCommand() => new(
        PeriodStart: DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-30)),
        PeriodEnd: DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1)));

    [Fact]
    public void Validate_ValidCommand_IsValid()
    {
        _sut.TestValidate(ValidCommand()).ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validate_EmptyPeriodStart_HasError()
    {
        var cmd = ValidCommand() with { PeriodStart = default };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.PeriodStart);
    }

    [Fact]
    public void Validate_EmptyPeriodEnd_HasError()
    {
        var cmd = ValidCommand() with { PeriodEnd = default };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.PeriodEnd);
    }

    [Fact]
    public void Validate_PeriodEndBeforePeriodStart_HasError()
    {
        var cmd = new RunReconciliationReportCommand(
            PeriodStart: DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-5)),
            PeriodEnd: DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-10)));

        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.PeriodEnd);
    }

    [Fact]
    public void Validate_RangeExceeds90Days_HasError()
    {
        var cmd = new RunReconciliationReportCommand(
            PeriodStart: DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-100)),
            PeriodEnd: DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1)));

        var result = _sut.TestValidate(cmd);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e =>
            e.ErrorMessage == "Reconciliation period must not exceed 90 days");
    }

    [Fact]
    public void Validate_FuturePeriodEnd_HasError()
    {
        var cmd = new RunReconciliationReportCommand(
            PeriodStart: DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-5)),
            PeriodEnd: DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)));

        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.PeriodEnd);
    }

    [Fact]
    public void Validate_Exactly90DayRange_HasError()
    {
        // Domain rejects ranges >= 90 days. Validator must reject exactly 90-day difference
        // to stay aligned with the domain constraint.
        var cmd = new RunReconciliationReportCommand(
            PeriodStart: DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-91)),
            PeriodEnd: DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1)));

        var result = _sut.TestValidate(cmd);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e =>
            e.ErrorMessage == "Reconciliation period must not exceed 90 days");
    }

    [Fact]
    public void Validate_89DayRange_IsValid()
    {
        // 89-day difference should pass both validator and domain
        var cmd = new RunReconciliationReportCommand(
            PeriodStart: DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-90)),
            PeriodEnd: DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1)));

        _sut.TestValidate(cmd).ShouldNotHaveAnyValidationErrors();
    }
}
