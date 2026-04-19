using FluentValidation;
using VelocityCredit.Application.Lending.Commands.Borrower;

namespace VelocityCredit.Application.Lending.Validators;

/// <summary>Validates <see cref="RunBureauCheckCommand"/> inputs.</summary>
public class RunBureauCheckCommandValidator : AbstractValidator<RunBureauCheckCommand>
{
    public RunBureauCheckCommandValidator()
    {
        RuleFor(x => x.BorrowerId)
            .NotEmpty().WithMessage("Borrower ID is required.");
    }
}
