using FluentValidation;
using VelocityCredit.Application.AI.Queries.GetCreditScore;

namespace VelocityCredit.Application.AI.Validators;

/// <summary>Validates GetCreditScoreQuery inputs.</summary>
public class GetCreditScoreQueryValidator : AbstractValidator<GetCreditScoreQuery>
{
    public GetCreditScoreQueryValidator()
    {
        RuleFor(x => x.BorrowerId)
            .NotEmpty().WithMessage("BorrowerId is required.");

        RuleFor(x => x.LoanProductId)
            .NotEmpty().WithMessage("LoanProductId is required.");

        RuleFor(x => x.LoanApplicationId)
            .Must(x => x is null || x != Guid.Empty)
            .WithMessage("LoanApplicationId, when provided, must be a non-empty GUID.");

        RuleFor(x => x.LoanAmount)
            .GreaterThan(0).WithMessage("Loan amount must be greater than zero.")
            .LessThanOrEqualTo(50_00_000).WithMessage("Loan amount cannot exceed ₹50,00,000.");

        RuleFor(x => x.TenureMonths)
            .InclusiveBetween(3, 84).WithMessage("Tenure must be between 3 and 84 months.");

        RuleFor(x => x.ProposedEmi)
            .GreaterThan(0).WithMessage("Proposed EMI must be greater than zero.");
    }
}
