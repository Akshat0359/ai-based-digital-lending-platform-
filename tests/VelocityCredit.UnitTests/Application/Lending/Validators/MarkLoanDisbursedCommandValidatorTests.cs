using FluentValidation.TestHelper;
using VelocityCredit.Application.Lending.Commands.Loan;
using VelocityCredit.Application.Lending.Validators;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Lending.Validators;

[Trait("Category", "Unit")]
[Trait("Feature", "Validators")]
public class MarkLoanDisbursedCommandValidatorTests
{
    private readonly MarkLoanDisbursedCommandValidator _sut = new();

    private static MarkLoanDisbursedCommand ValidCommand() => new(
        LoanId: Guid.NewGuid(),
        DisbursedAt: DateTime.UtcNow.AddSeconds(-30),   // 30 seconds ago — clearly in the past
        DisbursementTransactionId: "TXN-20260412-001");

    // ── LoanId ────────────────────────────────────────────────────────────────

    [Fact]
    public void LoanId_Empty_HasValidationError()
    {
        var cmd = ValidCommand() with { LoanId = Guid.Empty };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.LoanId);
    }

    [Fact]
    public void LoanId_Valid_NoValidationError()
    {
        _sut.TestValidate(ValidCommand()).ShouldNotHaveValidationErrorFor(x => x.LoanId);
    }

    // ── DisbursedAt ───────────────────────────────────────────────────────────

    [Fact]
    public void DisbursedAt_FarInFuture_HasValidationError()
    {
        var cmd = ValidCommand() with { DisbursedAt = DateTime.UtcNow.AddHours(1) };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.DisbursedAt);
    }

    [Fact]
    public void DisbursedAt_BeforeYear2000_HasValidationError()
    {
        var cmd = ValidCommand() with { DisbursedAt = new DateTime(1999, 12, 31, 0, 0, 0, DateTimeKind.Utc) };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.DisbursedAt);
    }

    [Fact]
    public void DisbursedAt_RecentPast_NoValidationError()
    {
        var cmd = ValidCommand() with { DisbursedAt = DateTime.UtcNow.AddMinutes(-10) };
        _sut.TestValidate(cmd).ShouldNotHaveValidationErrorFor(x => x.DisbursedAt);
    }

    [Fact]
    public void DisbursedAt_WithinGracePeriod_NoValidationError()
    {
        // 5-minute grace window allowed
        var cmd = ValidCommand() with { DisbursedAt = DateTime.UtcNow.AddMinutes(4) };
        _sut.TestValidate(cmd).ShouldNotHaveValidationErrorFor(x => x.DisbursedAt);
    }

    // ── DisbursementTransactionId (optional) ──────────────────────────────────

    [Fact]
    public void DisbursementTransactionId_WhenNull_NoValidationError()
    {
        var cmd = ValidCommand() with { DisbursementTransactionId = null };
        _sut.TestValidate(cmd).ShouldNotHaveValidationErrorFor(x => x.DisbursementTransactionId);
    }

    [Fact]
    public void DisbursementTransactionId_ExceedsMaxLength_HasValidationError()
    {
        var cmd = ValidCommand() with { DisbursementTransactionId = new string('T', 101) };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.DisbursementTransactionId);
    }

    [Fact]
    public void DisbursementTransactionId_AtMaxLength_NoValidationError()
    {
        var cmd = ValidCommand() with { DisbursementTransactionId = new string('T', 100) };
        _sut.TestValidate(cmd).ShouldNotHaveValidationErrorFor(x => x.DisbursementTransactionId);
    }

    [Fact]
    public void DisbursementTransactionId_ValidShortId_NoValidationError()
    {
        var cmd = ValidCommand() with { DisbursementTransactionId = "TXN-001" };
        _sut.TestValidate(cmd).ShouldNotHaveValidationErrorFor(x => x.DisbursementTransactionId);
    }

    // ── Full valid command ────────────────────────────────────────────────────

    [Fact]
    public void FullValidCommand_NoValidationErrors()
    {
        _sut.TestValidate(ValidCommand()).ShouldNotHaveAnyValidationErrors();
    }
}
