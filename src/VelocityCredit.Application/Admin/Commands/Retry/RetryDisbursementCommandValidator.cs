using FluentValidation;

namespace VelocityCredit.Application.Admin.Commands.Retry;

/// <summary>
/// Validates <see cref="RetryDisbursementCommand"/> parameters.
/// </summary>
public sealed class RetryDisbursementCommandValidator
    : AbstractValidator<RetryDisbursementCommand>
{
    public RetryDisbursementCommandValidator()
    {
        RuleFor(c => c.DisbursementTransferId)
            .NotEmpty()
            .WithMessage("Disbursement transfer ID is required");

        RuleFor(c => c.Reason)
            .NotEmpty()
            .WithMessage("Reason for retry is required");

        RuleFor(c => c.Reason)
            .MaximumLength(500)
            .WithMessage("Reason must not exceed 500 characters");
    }
}
