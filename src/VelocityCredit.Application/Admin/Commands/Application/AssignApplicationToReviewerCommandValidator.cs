using FluentValidation;

namespace VelocityCredit.Application.Admin.Commands.Application;

/// <summary>
/// Validates <see cref="AssignApplicationToReviewerCommand"/> parameters.
/// </summary>
public sealed class AssignApplicationToReviewerCommandValidator
    : AbstractValidator<AssignApplicationToReviewerCommand>
{
    public AssignApplicationToReviewerCommandValidator()
    {
        RuleFor(c => c.ApplicationId)
            .NotEmpty()
            .WithMessage("Application ID is required");

        RuleFor(c => c.ReviewerAdminUserId)
            .NotEmpty()
            .WithMessage("Reviewer admin user ID is required");
    }
}
