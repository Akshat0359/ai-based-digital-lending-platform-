using FluentValidation;
using VelocityCredit.Application.AI.Commands.DetectAnomalies;

namespace VelocityCredit.Application.AI.Validators;

/// <summary>Validates DetectAnomaliesCommand inputs.</summary>
public class DetectAnomaliesCommandValidator : AbstractValidator<DetectAnomaliesCommand>
{
    public DetectAnomaliesCommandValidator()
    {
        RuleFor(x => x.BorrowerId)
            .NotEmpty().WithMessage("BorrowerId is required.");

        RuleFor(x => x.TransactionLogId)
            .Must(id => !id.HasValue || id.Value != Guid.Empty)
            .WithMessage("TransactionLogId must be a valid GUID if provided.");
    }
}
