using VelocityCredit.Domain.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Domain.Entities.Admin;

/// <summary>
/// Per-admin-user configuration for alert thresholds and notification preferences.
/// Determines which admin alerts are sent and at what thresholds.
/// </summary>
public class AdminNotificationPreference : BaseEntity
{
    /// <summary>The admin user this preference belongs to (unique per user).</summary>
    public Guid AdminUserId { get; private set; }

    public bool NotifyOnHighRiskApplication { get; private set; } = true;
    public bool NotifyOnReconciliationMismatch { get; private set; } = true;
    public bool NotifyOnNpaThresholdBreach { get; private set; } = true;
    public bool NotifyOnModelPerformanceDrop { get; private set; } = true;
    public bool NotifyOnDisbursementFailure { get; private set; } = true;
    public bool NotifyOnAnomalyDetected { get; private set; } = true;

    /// <summary>NPA rate threshold for alert (%).</summary>
    public decimal NpaThresholdPercent { get; private set; } = 5.00m;

    /// <summary>Minimum acceptable model accuracy (AUC × 100).</summary>
    public decimal ModelAccuracyThresholdPercent { get; private set; } = 70.00m;

    /// <summary>Preferred alert delivery channel.</summary>
    public AdminAlertChannel AlertChannel { get; private set; } = AdminAlertChannel.InApp;

    // Private constructor for EF Core
    private AdminNotificationPreference() { }

    /// <summary>Creates preference with all defaults for the given admin user.</summary>
    public static AdminNotificationPreference CreateDefault(Guid adminUserId)
    {
        if (adminUserId == Guid.Empty)
            throw new ArgumentException("Admin user ID is required.", nameof(adminUserId));

        return new AdminNotificationPreference { AdminUserId = adminUserId };
    }

    /// <summary>Updates notification preference fields.</summary>
    public void Update(
        bool notifyOnHighRiskApplication,
        bool notifyOnReconciliationMismatch,
        bool notifyOnNpaThresholdBreach,
        bool notifyOnModelPerformanceDrop,
        bool notifyOnDisbursementFailure,
        bool notifyOnAnomalyDetected,
        decimal npaThresholdPercent,
        decimal modelAccuracyThresholdPercent,
        AdminAlertChannel alertChannel)
    {
        if (npaThresholdPercent is < 0 or > 100)
            throw new ArgumentOutOfRangeException(
                nameof(npaThresholdPercent), "Must be between 0 and 100.");
        if (modelAccuracyThresholdPercent is < 0 or > 100)
            throw new ArgumentOutOfRangeException(
                nameof(modelAccuracyThresholdPercent), "Must be between 0 and 100.");

        NotifyOnHighRiskApplication = notifyOnHighRiskApplication;
        NotifyOnReconciliationMismatch = notifyOnReconciliationMismatch;
        NotifyOnNpaThresholdBreach = notifyOnNpaThresholdBreach;
        NotifyOnModelPerformanceDrop = notifyOnModelPerformanceDrop;
        NotifyOnDisbursementFailure = notifyOnDisbursementFailure;
        NotifyOnAnomalyDetected = notifyOnAnomalyDetected;
        NpaThresholdPercent = npaThresholdPercent;
        ModelAccuracyThresholdPercent = modelAccuracyThresholdPercent;
        AlertChannel = alertChannel;
    }
}
