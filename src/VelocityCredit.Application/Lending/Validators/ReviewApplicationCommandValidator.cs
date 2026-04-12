using FluentValidation;
using VelocityCredit.Application.Lending.Commands.LoanApplication;

namespace VelocityCredit.Application.Lending.Validators;

/// <summary>Validates <see cref="ReviewApplicationCommand"/>. Rejection requires a reason; approval requires amount and tenure.</summary>
public class ReviewApplicationCommandValidator : AbstractValidator<ReviewApplicationCommand>
{
    public ReviewApplicationCommandValidator()
    {
        RuleFor(x => x.ApplicationId)
            .NotEmpty().WithMessage("Application ID is required.");

        // Rejection path: reason is mandatory
        When(x => !x.Approve, () =>
        {
            RuleFor(x => x.RejectionReason)
                .NotEmpty().WithMessage("Rejection reason is required when rejecting an application.")
                .MaximumLength(1000).WithMessage("Rejection reason cannot exceed 1000 characters.");
        });

        // Approval path: amount and tenure are mandatory
        When(x => x.Approve, () =>
        {
            RuleFor(x => x.ApprovedAmount)
                .NotNull().WithMessage("Approved amount is required when approving an application.")
                .GreaterThan(0).WithMessage("Approved amount must be greater than zero.");

            RuleFor(x => x.ApprovedTenureMonths)
                .NotNull().WithMessage("Approved tenure is required when approving an application.")
                .GreaterThan(0).WithMessage("Approved tenure must be at least 1 month.");
        });

        RuleFor(x => x.Notes)
            .MaximumLength(2000).WithMessage("Notes cannot exceed 2000 characters.")
            .When(x => x.Notes is not null);

        RuleFor(x => x.ApprovalConditions)
            .MaximumLength(2000).WithMessage("Approval conditions cannot exceed 2000 characters.")
            .When(x => x.ApprovalConditions is not null);
    }
}
