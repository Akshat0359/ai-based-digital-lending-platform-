using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Admin.Commands.Dashboard;

/// <summary>
/// Updates the notification preferences for an admin user.
/// </summary>
public sealed record UpdateAdminNotificationPreferenceCommand(
    Guid AdminUserId,
    bool NotifyOnHighRiskApplication,
    bool NotifyOnReconciliationMismatch,
    bool NotifyOnNpaThresholdBreach,
    bool NotifyOnModelPerformanceDrop,
    bool NotifyOnDisbursementFailure,
    bool NotifyOnAnomalyDetected,
    decimal NpaThresholdPercent,
    decimal ModelAccuracyThresholdPercent,
    AdminAlertChannel AlertChannel) : IRequest<Result<Guid>>;
