using FluentValidation;
using VelocityCredit.Application.AI.Queries.GetLoanRecommendations;

namespace VelocityCredit.Application.AI.Validators;

/// <summary>Validates GetLoanRecommendationsQuery inputs.</summary>
public class GetLoanRecommendationsQueryValidator
    : AbstractValidator<GetLoanRecommendationsQuery>
{
    public GetLoanRecommendationsQueryValidator()
    {
        RuleFor(x => x.BorrowerId)
            .NotEmpty().WithMessage("BorrowerId is required.");
    }
}
