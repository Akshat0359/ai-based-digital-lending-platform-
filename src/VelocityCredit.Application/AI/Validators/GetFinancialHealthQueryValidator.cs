using FluentValidation;
using VelocityCredit.Application.AI.Queries.GetFinancialHealth;

namespace VelocityCredit.Application.AI.Validators;

/// <summary>Validates GetFinancialHealthQuery inputs.</summary>
public class GetFinancialHealthQueryValidator : AbstractValidator<GetFinancialHealthQuery>
{
    public GetFinancialHealthQueryValidator()
    {
        RuleFor(x => x.BorrowerId)
            .NotEmpty().WithMessage("BorrowerId is required.");
    }
}
