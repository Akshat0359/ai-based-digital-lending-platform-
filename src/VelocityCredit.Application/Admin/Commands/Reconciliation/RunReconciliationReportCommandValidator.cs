using FluentValidation;

namespace VelocityCredit.Application.Admin.Commands.Reconciliation;

/// <summary>
/// Validates <see cref="RunReconciliationReportCommand"/> parameters.
/// </summary>
public sealed class RunReconciliationReportCommandValidator
    : AbstractValidator<RunReconciliationReportCommand>
{
    private const int MaxPeriodDays = 90;

    public RunReconciliationReportCommandValidator()
    {
        RuleFor(c => c.PeriodStart)
            .NotEmpty()
            .WithMessage("Period start date is required");

        RuleFor(c => c.PeriodEnd)
            .NotEmpty()
            .WithMessage("Period end date is required");

        RuleFor(c => c.PeriodEnd)
            .GreaterThanOrEqualTo(c => c.PeriodStart)
            .WithMessage("Period end must be on or after period start");

        RuleFor(c => c)
            .Must(c => c.PeriodEnd.DayNumber - c.PeriodStart.DayNumber <= MaxPeriodDays)
            .WithMessage("Reconciliation period must not exceed 90 days");

        RuleFor(c => c.PeriodEnd)
            .Must(end => end <= DateOnly.FromDateTime(DateTime.UtcNow))
            .WithMessage("Period end cannot be in the future");
    }
}
