using FluentValidation;
using VelocityCredit.Application.Lending.Commands.LoanApplication;

namespace VelocityCredit.Application.Lending.Validators;

/// <summary>Validates <see cref="CreateLoanApplicationCommand"/> inputs before the handler runs.</summary>
public class CreateLoanApplicationCommandValidator : AbstractValidator<CreateLoanApplicationCommand>
{
    private const int MaxPurposeLength = 500;

    public CreateLoanApplicationCommandValidator()
    {
        RuleFor(x => x.LoanProductId)
            .NotEmpty().WithMessage("Loan product must be selected.");

        RuleFor(x => x.RequestedAmount)
            .GreaterThan(0).WithMessage("Requested amount must be greater than zero.")
            .LessThanOrEqualTo(100_000_000).WithMessage("Requested amount cannot exceed ₹10 crore.");

        RuleFor(x => x.RequestedTenureMonths)
            .GreaterThan(0).WithMessage("Tenure must be at least 1 month.")
            .LessThanOrEqualTo(360).WithMessage("Tenure cannot exceed 360 months (30 years).");

        RuleFor(x => x.Purpose)
            .NotEmpty().WithMessage("Loan purpose is required.")
            .MaximumLength(MaxPurposeLength)
            .WithMessage($"Purpose cannot exceed {MaxPurposeLength} characters.");
    }
}
