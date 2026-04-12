using FluentValidation;
using VelocityCredit.Application.Lending.Commands.Loan;

namespace VelocityCredit.Application.Lending.Validators;

/// <summary>Validates <see cref="MarkLoanDisbursedCommand"/> inputs.</summary>
public class MarkLoanDisbursedCommandValidator : AbstractValidator<MarkLoanDisbursedCommand>
{
    public MarkLoanDisbursedCommandValidator()
    {
        RuleFor(x => x.LoanId)
            .NotEmpty().WithMessage("Loan ID is required.");

        RuleFor(x => x.DisbursedAt)
            .LessThanOrEqualTo(DateTime.UtcNow.AddMinutes(5))
            .WithMessage("Disbursement date cannot be in the future.")
            .GreaterThan(new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc))
            .WithMessage("Disbursement date appears invalid.");

        RuleFor(x => x.DisbursementTransactionId)
            .MaximumLength(100).WithMessage("Transaction ID cannot exceed 100 characters.")
            .When(x => x.DisbursementTransactionId is not null);
    }
}
