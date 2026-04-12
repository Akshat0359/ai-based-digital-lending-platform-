using FluentValidation;
using VelocityCredit.Application.Lending.Queries.LoanProduct;

namespace VelocityCredit.Application.Lending.Validators;

/// <summary>Validates <see cref="CalculateEmiQuery"/> inputs before the pure computation runs.</summary>
public class CalculateEmiQueryValidator : AbstractValidator<CalculateEmiQuery>
{
    public CalculateEmiQueryValidator()
    {
        RuleFor(x => x.Principal)
            .GreaterThan(0).WithMessage("Principal must be greater than zero.")
            .LessThanOrEqualTo(100_000_000).WithMessage("Principal cannot exceed ₹10 crore.");

        RuleFor(x => x.InterestRatePerAnnum)
            .GreaterThan(0).WithMessage("Interest rate must be greater than zero.")
            .LessThanOrEqualTo(100).WithMessage("Interest rate cannot exceed 100% per annum.");

        RuleFor(x => x.TenureMonths)
            .GreaterThan(0).WithMessage("Tenure must be at least 1 month.")
            .LessThanOrEqualTo(360).WithMessage("Tenure cannot exceed 360 months (30 years).");
    }
}
