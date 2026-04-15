using FluentValidation;

namespace VelocityCredit.Application.Admin.Commands.Dashboard;

/// <summary>
/// Validates <see cref="UpdateAdminNotificationPreferenceCommand"/> parameters.
/// </summary>
public sealed class UpdateAdminNotificationPreferenceCommandValidator
    : AbstractValidator<UpdateAdminNotificationPreferenceCommand>
{
    public UpdateAdminNotificationPreferenceCommandValidator()
    {
        RuleFor(c => c.AdminUserId)
            .NotEmpty()
            .WithMessage("Admin user ID is required");

        RuleFor(c => c.NpaThresholdPercent)
            .InclusiveBetween(0, 100)
            .WithMessage("NPA threshold must be between 0 and 100 percent");

        RuleFor(c => c.ModelAccuracyThresholdPercent)
            .InclusiveBetween(0, 100)
            .WithMessage("Model accuracy threshold must be between 0 and 100 percent");

        RuleFor(c => c.AlertChannel)
            .IsInEnum()
            .WithMessage("Invalid alert channel");
    }
}
