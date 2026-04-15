using FluentValidation;

namespace VelocityCredit.Application.Admin.Commands.Dashboard;

/// <summary>
/// Validates <see cref="RefreshDashboardSnapshotCommand"/> parameters.
/// </summary>
public sealed class RefreshDashboardSnapshotCommandValidator
    : AbstractValidator<RefreshDashboardSnapshotCommand>
{
    public RefreshDashboardSnapshotCommandValidator()
    {
        RuleFor(c => c.Date)
            .Must(date => date is null || date.Value <= DateOnly.FromDateTime(DateTime.UtcNow))
            .WithMessage("Cannot generate snapshot for a future date");
    }
}
