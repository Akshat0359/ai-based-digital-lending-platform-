using FluentValidation.TestHelper;
using VelocityCredit.Application.AI.Commands.DetectAnomalies;
using VelocityCredit.Application.AI.Commands.DismissAnomalyAlert;
using VelocityCredit.Application.AI.Queries.GetFinancialHealth;
using VelocityCredit.Application.AI.Queries.GetLoanRecommendations;
using VelocityCredit.Application.AI.Validators;
using Xunit;

namespace VelocityCredit.UnitTests.Application.AI.Validators;

[Trait("Category", "Unit")]
[Trait("Feature", "AI")]
[Trait("Validator", "AIValidators")]
public class AiValidatorTests
{
    // ── DetectAnomaliesCommandValidator ────────────────────────────────────────

    [Fact]
    public void DetectAnomalies_ValidCommand_PassesValidation()
    {
        var validator = new DetectAnomaliesCommandValidator();
        var command = new DetectAnomaliesCommand(Guid.NewGuid(), null);

        var result = validator.TestValidate(command);
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void DetectAnomalies_EmptyBorrowerId_Fails()
    {
        var validator = new DetectAnomaliesCommandValidator();
        var command = new DetectAnomaliesCommand(Guid.Empty, null);

        var result = validator.TestValidate(command);
        result.ShouldHaveValidationErrorFor(x => x.BorrowerId);
    }

    [Fact]
    public void DetectAnomalies_EmptyTransactionLogId_Fails()
    {
        var validator = new DetectAnomaliesCommandValidator();
        var command = new DetectAnomaliesCommand(Guid.NewGuid(), Guid.Empty);

        var result = validator.TestValidate(command);
        result.ShouldHaveValidationErrorFor(x => x.TransactionLogId);
    }

    [Fact]
    public void DetectAnomalies_ValidTransactionLogId_Passes()
    {
        var validator = new DetectAnomaliesCommandValidator();
        var command = new DetectAnomaliesCommand(Guid.NewGuid(), Guid.NewGuid());

        var result = validator.TestValidate(command);
        result.ShouldNotHaveAnyValidationErrors();
    }

    // ── DismissAnomalyAlertCommandValidator ───────────────────────────────────

    [Fact]
    public void DismissAlert_ValidCommand_PassesValidation()
    {
        var validator = new DismissAnomalyAlertCommandValidator();
        var command = new DismissAnomalyAlertCommand(
            Guid.NewGuid(), "This is a valid dismissal reason.");

        var result = validator.TestValidate(command);
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void DismissAlert_EmptyAlertId_Fails()
    {
        var validator = new DismissAnomalyAlertCommandValidator();
        var command = new DismissAnomalyAlertCommand(Guid.Empty, "Valid reason text");

        var result = validator.TestValidate(command);
        result.ShouldHaveValidationErrorFor(x => x.AlertId);
    }

    [Fact]
    public void DismissAlert_EmptyReason_Fails()
    {
        var validator = new DismissAnomalyAlertCommandValidator();
        var command = new DismissAnomalyAlertCommand(Guid.NewGuid(), "");

        var result = validator.TestValidate(command);
        result.ShouldHaveValidationErrorFor(x => x.DismissalReason);
    }

    [Fact]
    public void DismissAlert_ShortReason_Fails()
    {
        var validator = new DismissAnomalyAlertCommandValidator();
        var command = new DismissAnomalyAlertCommand(Guid.NewGuid(), "Too short");

        var result = validator.TestValidate(command);
        result.ShouldHaveValidationErrorFor(x => x.DismissalReason);
    }

    [Fact]
    public void DismissAlert_LongReason_Fails()
    {
        var validator = new DismissAnomalyAlertCommandValidator();
        var command = new DismissAnomalyAlertCommand(
            Guid.NewGuid(), new string('A', 501));

        var result = validator.TestValidate(command);
        result.ShouldHaveValidationErrorFor(x => x.DismissalReason);
    }

    [Fact]
    public void DismissAlert_ReasonAtMinLength_Passes()
    {
        var validator = new DismissAnomalyAlertCommandValidator();
        var command = new DismissAnomalyAlertCommand(
            Guid.NewGuid(), "0123456789"); // exactly 10 chars

        var result = validator.TestValidate(command);
        result.ShouldNotHaveValidationErrorFor(x => x.DismissalReason);
    }

    // ── GetFinancialHealthQueryValidator ───────────────────────────────────────

    [Fact]
    public void FinancialHealth_ValidQuery_PassesValidation()
    {
        var validator = new GetFinancialHealthQueryValidator();
        var query = new GetFinancialHealthQuery(Guid.NewGuid());

        var result = validator.TestValidate(query);
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void FinancialHealth_EmptyBorrowerId_Fails()
    {
        var validator = new GetFinancialHealthQueryValidator();
        var query = new GetFinancialHealthQuery(Guid.Empty);

        var result = validator.TestValidate(query);
        result.ShouldHaveValidationErrorFor(x => x.BorrowerId);
    }

    // ── GetLoanRecommendationsQueryValidator ──────────────────────────────────

    [Fact]
    public void LoanRecommendations_ValidQuery_PassesValidation()
    {
        var validator = new GetLoanRecommendationsQueryValidator();
        var query = new GetLoanRecommendationsQuery(Guid.NewGuid());

        var result = validator.TestValidate(query);
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void LoanRecommendations_EmptyBorrowerId_Fails()
    {
        var validator = new GetLoanRecommendationsQueryValidator();
        var query = new GetLoanRecommendationsQuery(Guid.Empty);

        var result = validator.TestValidate(query);
        result.ShouldHaveValidationErrorFor(x => x.BorrowerId);
    }
}
