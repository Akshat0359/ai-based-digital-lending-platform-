using FluentValidation;

namespace VelocityCredit.Application.Admin.Commands.Export;

/// <summary>
/// Validates <see cref="ExportReconciliationReportCommand"/> parameters.
/// </summary>
public sealed class ExportReconciliationReportCommandValidator
    : AbstractValidator<ExportReconciliationReportCommand>
{
    public ExportReconciliationReportCommandValidator()
    {
        RuleFor(c => c.ReportId)
            .NotEmpty()
            .WithMessage("Report ID is required");

        RuleFor(c => c.Format)
            .IsInEnum()
            .WithMessage("Invalid export format. Allowed: CSV, Excel");
    }
}
