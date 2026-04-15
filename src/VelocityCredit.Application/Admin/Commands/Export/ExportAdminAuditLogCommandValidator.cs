using FluentValidation;

namespace VelocityCredit.Application.Admin.Commands.Export;

/// <summary>
/// Validates <see cref="ExportAdminAuditLogCommand"/> parameters.
/// </summary>
public sealed class ExportAdminAuditLogCommandValidator
    : AbstractValidator<ExportAdminAuditLogCommand>
{
    private const int MaxRangeDays = 365;

    public ExportAdminAuditLogCommandValidator()
    {
        RuleFor(c => c.StartDate)
            .NotEmpty()
            .WithMessage("Start date is required");

        RuleFor(c => c.EndDate)
            .NotEmpty()
            .WithMessage("End date is required");

        RuleFor(c => c.EndDate)
            .GreaterThanOrEqualTo(c => c.StartDate)
            .WithMessage("End date must be on or after start date");

        RuleFor(c => c)
            .Must(c => c.EndDate.DayNumber - c.StartDate.DayNumber <= MaxRangeDays)
            .WithMessage("Export date range must not exceed 365 days");

        RuleFor(c => c.Format)
            .IsInEnum()
            .WithMessage("Invalid export format. Allowed: CSV, Excel");
    }
}
