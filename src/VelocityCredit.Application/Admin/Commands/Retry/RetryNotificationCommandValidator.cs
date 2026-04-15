using FluentValidation;

namespace VelocityCredit.Application.Admin.Commands.Retry;

/// <summary>
/// Validates <see cref="RetryNotificationCommand"/> parameters.
/// </summary>
public sealed class RetryNotificationCommandValidator
    : AbstractValidator<RetryNotificationCommand>
{
    public RetryNotificationCommandValidator()
    {
        RuleFor(c => c.NotificationId)
            .NotEmpty()
            .WithMessage("Notification ID is required");

        RuleFor(c => c.Reason)
            .NotEmpty()
            .WithMessage("Reason for retry is required");

        RuleFor(c => c.Reason)
            .MaximumLength(500)
            .WithMessage("Reason must not exceed 500 characters");
    }
}
