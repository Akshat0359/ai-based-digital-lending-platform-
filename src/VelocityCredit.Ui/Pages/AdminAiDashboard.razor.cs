using Microsoft.AspNetCore.Components;
using MudBlazor;
using VelocityCredit.Contracts.Admin;

namespace VelocityCredit.Ui.Pages;

/// <summary>
/// Admin AI Dashboard page (Phase 5 enhanced).
/// Displays model cards with AUC gauges, detailed metrics table,
/// alert panel with severity filtering, and prediction volume summary.
/// </summary>
public partial class AdminAiDashboard : ComponentBase
{
    private AiDashboardDto? dashboard;
    private List<AiAlertDto> filteredAlerts = [];
    private List<AiAlertDto> allAlerts = [];
    private AiAlertSeverity? alertSeverityFilter;
    private bool isLoading = true;
    private string? errorMessage;

    /// <summary>Gets or sets the snackbar service for notifications.</summary>
    [Inject]
    public ISnackbar Snackbar { get; set; } = default!;

    /// <summary>Gets or sets the navigation manager.</summary>
    [Inject]
    public NavigationManager NavigationManager { get; set; } = default!;

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        await LoadDashboardAsync();
    }

    private async Task LoadDashboardAsync()
    {
        isLoading = true;
        errorMessage = null;

        try
        {
            await LoadMockDashboardDataAsync();
        }
        catch (Exception ex)
        {
            errorMessage = $"An error occurred: {ex.Message}";
        }
        finally
        {
            isLoading = false;
        }
    }

    private Task LoadMockDashboardDataAsync()
    {
        var now = DateTime.UtcNow;

        var models = new List<AiModelMetricsDto>
        {
            new()
            {
                ModelName = "Credit Scoring",
                ModelVersion = "v2.3.1",
                Status = "Active",
                LastRetrainedAt = now.AddDays(-12),
                NextScheduledRetrain = now.AddDays(18),
                Auc = 0.89m,
                Precision = 0.87m,
                Recall = 0.84m,
                F1Score = 0.855m,
                Threshold = 0.50m,
                PredictionsLast24h = 1_247,
                PredictionsLast7d = 8_631,
                PredictionsLast30d = 34_892
            },
            new()
            {
                ModelName = "Loan Recommendation",
                ModelVersion = "v1.8.0",
                Status = "Active",
                LastRetrainedAt = now.AddDays(-25),
                NextScheduledRetrain = now.AddDays(5),
                Auc = 0.82m,
                Precision = 0.79m,
                Recall = 0.81m,
                F1Score = 0.80m,
                Threshold = 0.45m,
                PredictionsLast24h = 832,
                PredictionsLast7d = 5_714,
                PredictionsLast30d = 22_340
            },
            new()
            {
                ModelName = "Anomaly Detection",
                ModelVersion = "v3.1.2",
                Status = "Active",
                LastRetrainedAt = now.AddDays(-5),
                NextScheduledRetrain = now.AddDays(25),
                Auc = 0.91m,
                Precision = 0.93m,
                Recall = 0.88m,
                F1Score = 0.904m,
                Threshold = 0.60m,
                PredictionsLast24h = 3_489,
                PredictionsLast7d = 24_120,
                PredictionsLast30d = 98_450
            },
            new()
            {
                ModelName = "Financial Health",
                ModelVersion = "v1.2.0",
                Status = "Active",
                LastRetrainedAt = now.AddDays(-18),
                NextScheduledRetrain = now.AddDays(12),
                Auc = 0.85m,
                Precision = 0.83m,
                Recall = 0.82m,
                F1Score = 0.825m,
                Threshold = 0.55m,
                PredictionsLast24h = 567,
                PredictionsLast7d = 3_890,
                PredictionsLast30d = 15_640
            }
        };

        allAlerts =
        [
            new()
            {
                Id = Guid.NewGuid(),
                ModelName = "Loan Recommendation",
                Severity = AiAlertSeverity.Critical,
                Message = "AUC dropped below 0.80 threshold — retrain recommended immediately.",
                DetectedAt = now.AddHours(-2),
                IsAcknowledged = false
            },
            new()
            {
                Id = Guid.NewGuid(),
                ModelName = "Credit Scoring",
                Severity = AiAlertSeverity.Medium,
                Message = "Prediction latency increased by 15% over the past 24 hours.",
                DetectedAt = now.AddHours(-8),
                IsAcknowledged = false
            },
            new()
            {
                Id = Guid.NewGuid(),
                ModelName = "Financial Health",
                Severity = AiAlertSeverity.Low,
                Message = "Scheduled retrain completed successfully with minor metric variance.",
                DetectedAt = now.AddDays(-1),
                IsAcknowledged = false
            }
        ];

        dashboard = new AiDashboardDto
        {
            Models = models,
            PredictionVolume = new AiPredictionVolumeDto
            {
                Last24Hours = models.Sum(m => m.PredictionsLast24h),
                Last7Days = models.Sum(m => m.PredictionsLast7d),
                Last30Days = models.Sum(m => m.PredictionsLast30d)
            },
            Alerts = allAlerts,
            GeneratedAt = now
        };

        filteredAlerts = new List<AiAlertDto>(allAlerts);
        return Task.CompletedTask;
    }

    private void HandleAlertFilter(AiAlertSeverity? severity)
    {
        alertSeverityFilter = severity;
        filteredAlerts = severity.HasValue
            ? allAlerts.Where(a => a.Severity == severity.Value && !a.IsAcknowledged).ToList()
            : allAlerts.Where(a => !a.IsAcknowledged).ToList();
    }

    private void HandleAcknowledge(Guid alertId)
    {
        var alert = allAlerts.FirstOrDefault(a => a.Id == alertId);
        if (alert is null)
        {
            return;
        }

        allAlerts.Remove(alert);
        filteredAlerts.Remove(alert);
        Snackbar.Add($"Alert for {alert.ModelName} acknowledged.", Severity.Success);
    }

    internal static Color GetAucColor(decimal auc) => auc switch
    {
        >= 0.85m => Color.Success,
        >= 0.70m => Color.Warning,
        _ => Color.Error
    };

    internal static Color GetStatusColor(string status) => status switch
    {
        "Active" or "OK" => Color.Success,
        "Degraded" => Color.Warning,
        "Offline" or "Error" => Color.Error,
        _ => Color.Default
    };

    internal static string GetStatusIcon(string status) => status switch
    {
        "Active" or "OK" => "●",
        "Degraded" => "●",
        "Offline" or "Error" => "●",
        _ => "○"
    };

    internal static Color GetAlertSeverityColor(AiAlertSeverity severity) => severity switch
    {
        AiAlertSeverity.Critical => Color.Error,
        AiAlertSeverity.High => Color.Error,
        AiAlertSeverity.Medium => Color.Warning,
        AiAlertSeverity.Low => Color.Info,
        _ => Color.Default
    };

    internal static string GetAlertSeverityIcon(AiAlertSeverity severity) => severity switch
    {
        AiAlertSeverity.Critical => "🔴",
        AiAlertSeverity.High => "🟠",
        AiAlertSeverity.Medium => "🟡",
        AiAlertSeverity.Low => "🟢",
        _ => "⚪"
    };
}
