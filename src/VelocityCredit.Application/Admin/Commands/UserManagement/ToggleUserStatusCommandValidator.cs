using FluentValidation;

namespace VelocityCredit.Application.Admin.Commands.UserManagement;

/// <summary>
/// Validates <see cref="ToggleUserStatusCommand"/> parameters.
/// </summary>
public sealed class ToggleUserStatusCommandValidator
    : AbstractValidator<ToggleUserStatusCommand>
{
    public ToggleUserStatusCommandValidator()
    {
        RuleFor(c => c.UserId)
            .NotEmpty()
            .WithMessage("User ID is required");

        RuleFor(c => c.Reason)
            .NotEmpty()
            .WithMessage("Reason is required for status changes");

        RuleFor(c => c.Reason)
            .MaximumLength(1000)
            .WithMessage("Reason must not exceed 1000 characters");
    }
}
