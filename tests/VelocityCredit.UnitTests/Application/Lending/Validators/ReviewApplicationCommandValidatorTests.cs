using FluentValidation.TestHelper;
using VelocityCredit.Application.Lending.Commands.LoanApplication;
using VelocityCredit.Application.Lending.Validators;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Lending.Validators;

[Trait("Category", "Unit")]
[Trait("Feature", "Validators")]
public class ReviewApplicationCommandValidatorTests
{
    private readonly ReviewApplicationCommandValidator _sut = new();

    private static ReviewApplicationCommand ValidApproveCommand() => new(
        ApplicationId: Guid.NewGuid(),
        Approve: true,
        ApprovedAmount: 100_000m,
        ApprovedTenureMonths: 24,
        Notes: null,
        ApprovalConditions: null,
        RejectionReason: null);

    private static ReviewApplicationCommand ValidRejectCommand() => new(
        ApplicationId: Guid.NewGuid(),
        Approve: false,
        ApprovedAmount: null,
        ApprovedTenureMonths: null,
        Notes: null,
        ApprovalConditions: null,
        RejectionReason: "Low CIBIL score");

    // ── ApplicationId ─────────────────────────────────────────────────────────

    [Fact]
    public void ApplicationId_Empty_HasValidationError()
    {
        var cmd = ValidApproveCommand() with { ApplicationId = Guid.Empty };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.ApplicationId);
    }

    [Fact]
    public void ApplicationId_Valid_NoValidationError()
    {
        _sut.TestValidate(ValidApproveCommand()).ShouldNotHaveValidationErrorFor(x => x.ApplicationId);
    }

    // ── Reject: RejectionReason required ─────────────────────────────────────

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void RejectionReason_WhenRejectAndNullOrEmpty_HasValidationError(string? reason)
    {
        var cmd = ValidRejectCommand() with { RejectionReason = reason };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.RejectionReason);
    }

    [Fact]
    public void RejectionReason_WhenRejectAndExceedsMaxLength_HasValidationError()
    {
        var cmd = ValidRejectCommand() with { RejectionReason = new string('x', 1001) };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.RejectionReason);
    }

    [Fact]
    public void RejectionReason_WhenApprove_NotRequired()
    {
        // When Approve=true, RejectionReason is irrelevant — no error expected
        var cmd = ValidApproveCommand() with { RejectionReason = null };
        _sut.TestValidate(cmd).ShouldNotHaveValidationErrorFor(x => x.RejectionReason);
    }

    // ── Approve: ApprovedAmount required ─────────────────────────────────────

    [Fact]
    public void ApprovedAmount_WhenApproveAndNull_HasValidationError()
    {
        var cmd = ValidApproveCommand() with { ApprovedAmount = null };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.ApprovedAmount);
    }

    [Fact]
    public void ApprovedAmount_WhenApproveAndZero_HasValidationError()
    {
        var cmd = ValidApproveCommand() with { ApprovedAmount = 0m };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.ApprovedAmount);
    }

    [Fact]
    public void ApprovedAmount_WhenApproveAndPositive_NoValidationError()
    {
        _sut.TestValidate(ValidApproveCommand()).ShouldNotHaveValidationErrorFor(x => x.ApprovedAmount);
    }

    [Fact]
    public void ApprovedAmount_WhenReject_NotRequired()
    {
        // When Approve=false, ApprovedAmount is irrelevant — no error expected
        var cmd = ValidRejectCommand() with { ApprovedAmount = null };
        _sut.TestValidate(cmd).ShouldNotHaveValidationErrorFor(x => x.ApprovedAmount);
    }

    // ── Approve: ApprovedTenureMonths required ────────────────────────────────

    [Fact]
    public void ApprovedTenureMonths_WhenApproveAndNull_HasValidationError()
    {
        var cmd = ValidApproveCommand() with { ApprovedTenureMonths = null };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.ApprovedTenureMonths);
    }

    [Fact]
    public void ApprovedTenureMonths_WhenApproveAndZero_HasValidationError()
    {
        var cmd = ValidApproveCommand() with { ApprovedTenureMonths = 0 };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.ApprovedTenureMonths);
    }

    [Fact]
    public void ApprovedTenureMonths_WhenApproveAndPositive_NoValidationError()
    {
        _sut.TestValidate(ValidApproveCommand()).ShouldNotHaveValidationErrorFor(x => x.ApprovedTenureMonths);
    }

    // ── Notes (optional, max 2000) ────────────────────────────────────────────

    [Fact]
    public void Notes_WhenNull_NoValidationError()
    {
        var cmd = ValidApproveCommand() with { Notes = null };
        _sut.TestValidate(cmd).ShouldNotHaveValidationErrorFor(x => x.Notes);
    }

    [Fact]
    public void Notes_ExceedsMaxLength_HasValidationError()
    {
        var cmd = ValidApproveCommand() with { Notes = new string('n', 2001) };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.Notes);
    }

    [Fact]
    public void Notes_AtMaxLength_NoValidationError()
    {
        var cmd = ValidApproveCommand() with { Notes = new string('n', 2000) };
        _sut.TestValidate(cmd).ShouldNotHaveValidationErrorFor(x => x.Notes);
    }

    // ── ApprovalConditions (optional, max 2000) ───────────────────────────────

    [Fact]
    public void ApprovalConditions_ExceedsMaxLength_HasValidationError()
    {
        var cmd = ValidApproveCommand() with { ApprovalConditions = new string('c', 2001) };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.ApprovalConditions);
    }

    [Fact]
    public void ApprovalConditions_WhenNull_NoValidationError()
    {
        var cmd = ValidApproveCommand() with { ApprovalConditions = null };
        _sut.TestValidate(cmd).ShouldNotHaveValidationErrorFor(x => x.ApprovalConditions);
    }

    // ── Full valid commands ───────────────────────────────────────────────────

    [Fact]
    public void FullValidApproveCommand_NoValidationErrors()
    {
        _sut.TestValidate(ValidApproveCommand()).ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void FullValidRejectCommand_NoValidationErrors()
    {
        _sut.TestValidate(ValidRejectCommand()).ShouldNotHaveAnyValidationErrors();
    }
}
