using FluentValidation;

namespace VelocityCredit.Application.Admin.Commands.Reconciliation;

/// <summary>
/// Validates <see cref="ReconcilePaymentCommand"/> parameters.
/// </summary>
public sealed class ReconcilePaymentCommandValidator
    : AbstractValidator<ReconcilePaymentCommand>
{
    public ReconcilePaymentCommandValidator()
    {
        RuleFor(c => c.PaymentId)
            .NotEmpty()
            .WithMessage("Payment ID is required");

        RuleFor(c => c.Status)
            .IsInEnum()
            .WithMessage("Invalid reconciliation status");

        RuleFor(c => c.Notes)
            .MaximumLength(1000)
            .WithMessage("Notes must not exceed 1000 characters");
    }
}
