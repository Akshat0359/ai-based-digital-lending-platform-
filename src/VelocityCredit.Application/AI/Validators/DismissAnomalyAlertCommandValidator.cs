using FluentValidation;
using VelocityCredit.Application.AI.Commands.DismissAnomalyAlert;

namespace VelocityCredit.Application.AI.Validators;

/// <summary>Validates DismissAnomalyAlertCommand inputs.</summary>
public class DismissAnomalyAlertCommandValidator : AbstractValidator<DismissAnomalyAlertCommand>
{
    public DismissAnomalyAlertCommandValidator()
    {
        RuleFor(x => x.AlertId)
            .NotEmpty().WithMessage("AlertId is required.");

        RuleFor(x => x.DismissalReason)
            .NotEmpty().WithMessage("Dismissal reason is required.")
            .MinimumLength(10).WithMessage("Dismissal reason must be at least 10 characters.")
            .MaximumLength(500).WithMessage("Dismissal reason cannot exceed 500 characters.");
    }
}
