using Microsoft.AspNetCore.Components;
using MudBlazor;
using VelocityCredit.AdminApiClient.Services;
using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.AI;

namespace VelocityCredit.AdminUi.Pages;

/// <summary>
/// Admin AI Dashboard page (Phase 5 enhanced).
/// Displays model cards with AUC gauges, detailed metrics table,
/// alert panel with severity filtering, and prediction volume summary.
/// Consumes the Admin API via <see cref="IAdminAiApiClient"/> and projects
/// <see cref="AiDashboardResponseDto"/> into the richer display view-model.
/// </summary>
public partial class AdminAiDashboard : ComponentBase
{
    private AiDashboardDto? dashboard;
    private List<AiAlertDto> filteredAlerts = [];
    private List<AiAlertDto> allAlerts = [];
    private AiAlertSeverity? alertSeverityFilter;
    private bool isLoading = true;
    private string? errorMessage;

    /// <summary>Gets or sets the admin AI API client.</summary>
    [Inject]
    public IAdminAiApiClient AiApiClient { get; set; } = default!;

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
            var response = await AiApiClient.GetDashboardAsync();

            if (response is { Success: true, Data: not null })
            {
                dashboard = MapToDashboardView(response.Data);
                allAlerts = dashboard.Alerts.ToList();
                filteredAlerts = new List<AiAlertDto>(allAlerts);
            }
            else
            {
                errorMessage = response?.Message ?? "Failed to load AI dashboard.";
            }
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

    /// <summary>
    /// Projects an <see cref="AiDashboardResponseDto"/> returned by the Admin API
    /// into the richer <see cref="AiDashboardDto"/> view-model used by the razor template.
    /// Per-model quality metrics (AUC, precision, recall, F1, threshold) are read from
    /// the <see cref="ModelStatusDto.ReportedMetrics"/> dictionary when available.
    /// </summary>
    internal static AiDashboardDto MapToDashboardView(AiDashboardResponseDto source)
    {
        var now = DateTime.UtcNow;
        var models = source.Models
            .Select(m => MapModel(m, now))
            .ToList();

        var alerts = BuildAlertsFromSummary(source.RecentAlerts, now);

        return new AiDashboardDto
        {
            Models = models,
            PredictionVolume = new AiPredictionVolumeDto
            {
                Last24Hours = 0,
                Last7Days = 0,
                Last30Days = (int)models.Sum(m => (long)m.PredictionsLast30d),
            },
            Alerts = alerts,
            GeneratedAt = now,
        };
    }

    private static AiModelMetricsDto MapModel(ModelStatusDto source, DateTime now)
    {
        var metrics = source.ReportedMetrics ?? new Dictionary<string, double>();

        decimal ReadMetric(string key) =>
            metrics.TryGetValue(key, out var v) ? (decimal)v : 0m;

        var lastRetrained = source.LastUsed?.UtcDateTime ?? now;
        var predictions30d = source.TotalPredictions > int.MaxValue
            ? int.MaxValue
            : (int)source.TotalPredictions;

        return new AiModelMetricsDto
        {
            ModelName = FormatModelName(source.Name),
            ModelVersion = string.IsNullOrWhiteSpace(source.Version) ? "v1" : source.Version,
            Status = string.IsNullOrWhiteSpace(source.Status) ? "Unknown" : source.Status,
            LastRetrainedAt = lastRetrained,
            NextScheduledRetrain = null,
            Auc = ReadMetric("auc"),
            Precision = ReadMetric("precision"),
            Recall = ReadMetric("recall"),
            F1Score = ReadMetric("f1"),
            Threshold = ReadMetric("threshold"),
            PredictionsLast24h = 0,
            PredictionsLast7d = 0,
            PredictionsLast30d = predictions30d,
        };
    }

    private static string FormatModelName(string raw) => raw switch
    {
        null or "" => "Unknown Model",
        "credit_scoring" => "Credit Scoring",
        "loan_recommendation" => "Loan Recommendation",
        "anomaly_detection" => "Anomaly Detection",
        "financial_health" => "Financial Health",
        _ => raw,
    };

    /// <summary>
    /// Synthesises display alerts from the aggregate <see cref="AlertSummaryDto"/> counts.
    /// The API currently returns severity counts; we surface one summary row per non-zero
    /// severity so the Alerts panel renders meaningful information. When per-alert detail
    /// becomes available, this mapping can be replaced by the raw alert list.
    /// </summary>
    private static List<AiAlertDto> BuildAlertsFromSummary(AlertSummaryDto summary, DateTime now)
    {
        var alerts = new List<AiAlertDto>(capacity: 3);

        void AddIfPositive(int count, AiAlertSeverity severity, string label)
        {
            if (count <= 0)
            {
                return;
            }

            alerts.Add(new AiAlertDto
            {
                Id = Guid.NewGuid(),
                ModelName = "AI Platform",
                Severity = severity,
                Message = $"{count} {label} alert{(count == 1 ? string.Empty : "s")} pending review.",
                DetectedAt = now,
                IsAcknowledged = false,
            });
        }

        AddIfPositive(summary.HighSeverity, AiAlertSeverity.High, "high-severity");
        AddIfPositive(summary.MediumSeverity, AiAlertSeverity.Medium, "medium-severity");
        AddIfPositive(summary.LowSeverity, AiAlertSeverity.Low, "low-severity");

        return alerts;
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
