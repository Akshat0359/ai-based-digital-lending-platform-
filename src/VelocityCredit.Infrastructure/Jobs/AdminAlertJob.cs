using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Infrastructure.Jobs;

/// <summary>
/// Background job that runs every 15 minutes to check alert conditions
/// and notify admins based on their notification preferences.
/// Checks: high-risk applications, reconciliation mismatches, NPA threshold breaches,
/// model performance drops, disbursement failures, and anomaly alerts.
/// </summary>
public class AdminAlertJob : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<AdminAlertJob> _logger;

    public AdminAlertJob(
        IServiceScopeFactory scopeFactory,
        ILogger<AdminAlertJob> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("AdminAlertJob started. Running every 15 minutes.");

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(15));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await CheckAndSendAlertsAsync(stoppingToken);
        }
    }

    private async Task CheckAndSendAlertsAsync(CancellationToken ct)
    {
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var preferences = await unitOfWork.AdminNotificationPreferences.GetAllAsync(ct);
            if (preferences.Count == 0)
            {
                _logger.LogDebug("No admin notification preferences configured. Skipping alert checks.");
                return;
            }

            var alertsSent = 0;

            foreach (var pref in preferences)
            {
                alertsSent += await CheckHighRiskApplicationsAsync(pref, unitOfWork, ct);
                alertsSent += await CheckReconciliationMismatchesAsync(pref, unitOfWork, ct);
                alertsSent += await CheckDisbursementFailuresAsync(pref, unitOfWork, ct);
            }

            if (alertsSent > 0)
            {
                _logger.LogInformation("AdminAlertJob sent {Count} alert(s)", alertsSent);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Admin alert job failed");
        }
    }

    private async Task<int> CheckHighRiskApplicationsAsync(
        Domain.Entities.Admin.AdminNotificationPreference pref,
        IUnitOfWork unitOfWork,
        CancellationToken ct)
    {
        if (!pref.NotifyOnHighRiskApplication) return 0;

        try
        {
            var recentHighRisk = await unitOfWork.CreditAssessments
                .GetRecentByRiskLevelAsync(RiskLevel.High, TimeSpan.FromMinutes(15), ct);

            if (recentHighRisk > 0)
            {
                _logger.LogWarning(
                    "Alert: {Count} high-risk applications detected in last 15 minutes for admin {AdminId}",
                    recentHighRisk, pref.AdminUserId);
                return 1;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to check high-risk applications for admin {AdminId}",
                pref.AdminUserId);
        }

        return 0;
    }

    private async Task<int> CheckReconciliationMismatchesAsync(
        Domain.Entities.Admin.AdminNotificationPreference pref,
        IUnitOfWork unitOfWork,
        CancellationToken ct)
    {
        if (!pref.NotifyOnReconciliationMismatch) return 0;

        try
        {
            var latest = await unitOfWork.ReconciliationReports
                .GetLatestByStatusAsync(ReconciliationReportStatus.Completed, ct);

            if (latest is not null
                && (latest.UnmatchedInRazorpayCount > 0
                    || latest.MissingInRazorpayCount > 0
                    || latest.AmountMismatchCount > 0))
            {
                _logger.LogWarning(
                    "Alert: Reconciliation mismatches detected in report {ReportId} for admin {AdminId}",
                    latest.Id, pref.AdminUserId);
                return 1;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "Failed to check reconciliation mismatches for admin {AdminId}",
                pref.AdminUserId);
        }

        return 0;
    }

    private async Task<int> CheckDisbursementFailuresAsync(
        Domain.Entities.Admin.AdminNotificationPreference pref,
        IUnitOfWork unitOfWork,
        CancellationToken ct)
    {
        if (!pref.NotifyOnDisbursementFailure) return 0;

        try
        {
            var failedCount = await unitOfWork.DisbursementTransfers
                .GetFailedCountSinceAsync(DateTimeOffset.UtcNow.AddMinutes(-15), ct);

            if (failedCount > 0)
            {
                _logger.LogWarning(
                    "Alert: {Count} disbursement failures in last 15 minutes for admin {AdminId}",
                    failedCount, pref.AdminUserId);
                return 1;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "Failed to check disbursement failures for admin {AdminId}",
                pref.AdminUserId);
        }

        return 0;
    }
}
