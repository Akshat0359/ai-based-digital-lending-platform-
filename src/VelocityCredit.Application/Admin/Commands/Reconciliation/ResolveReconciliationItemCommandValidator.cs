using FluentValidation;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Admin.Commands.Reconciliation;

/// <summary>
/// Validates <see cref="ResolveReconciliationItemCommand"/> parameters.
/// </summary>
public sealed class ResolveReconciliationItemCommandValidator
    : AbstractValidator<ResolveReconciliationItemCommand>
{
    public ResolveReconciliationItemCommandValidator()
    {
        RuleFor(c => c.ItemId)
            .NotEmpty()
            .WithMessage("Reconciliation item ID is required");

        RuleFor(c => c.Resolution)
            .IsInEnum()
            .WithMessage("Invalid resolution value");

        RuleFor(c => c.Resolution)
            .NotEqual(ReconciliationResolution.Pending)
            .WithMessage("Resolution cannot be set to Pending");

        RuleFor(c => c.Notes)
            .NotEmpty()
            .When(c => c.Resolution is ReconciliationResolution.Ignored
                                    or ReconciliationResolution.Escalated)
            .WithMessage("Notes are required when ignoring or escalating a reconciliation item");

        RuleFor(c => c.Notes)
            .MaximumLength(1000)
            .WithMessage("Notes must not exceed 1000 characters");
    }
}
