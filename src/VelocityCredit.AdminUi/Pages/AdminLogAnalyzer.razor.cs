using Microsoft.AspNetCore.Components;
using MudBlazor;
using VelocityCredit.AdminApiClient.Services;
using VelocityCredit.Contracts.AI;

namespace VelocityCredit.AdminUi.Pages;

/// <summary>
/// Admin Log Analyzer page.
/// Displays aggregate financial analytics and anomaly counts pulled from the Admin API
/// (<see cref="IAdminDashboardApiClient"/> and <see cref="IAdminAiApiClient"/>).
/// Distribution charts and the detailed anomaly alert table render empty states until
/// the aggregate-analytics endpoint and the anomaly-alert listing endpoint are available.
/// </summary>
public partial class AdminLogAnalyzer : ComponentBase
{
    private AggregateStatsModel? stats;
    private List<AnomalyAlertModel> anomalyAlerts = [];
    private List<FraudIndicatorModel> fraudIndicators = [];
    private bool isLoading = true;
    private string? errorMessage;

    // Income Distribution chart data
    private List<ChartSeries> incomeChartSeries = [];
    private string[] incomeLabels = [];

    // Expense Categories chart data
    private double[] expenseData = [];
    private string[] expenseLabels = [];

    // Savings Rate Distribution chart data
    private List<ChartSeries> savingsChartSeries = [];
    private string[] savingsLabels = [];

    /// <summary>Gets or sets the admin dashboard API client (borrower counts, KPIs).</summary>
    [Inject]
    public IAdminDashboardApiClient DashboardApiClient { get; set; } = default!;

    /// <summary>Gets or sets the admin AI API client (alert aggregates).</summary>
    [Inject]
    public IAdminAiApiClient AiApiClient { get; set; } = default!;

    /// <summary>Gets or sets the navigation manager.</summary>
    [Inject]
    public NavigationManager NavigationManager { get; set; } = default!;

    /// <summary>Gets or sets the snackbar service for notifications.</summary>
    [Inject]
    public ISnackbar Snackbar { get; set; } = default!;

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        await LoadDataAsync();
    }

    private async Task LoadDataAsync()
    {
        isLoading = true;
        errorMessage = null;

        try
        {
            // Run both API calls in parallel; neither depends on the other.
            var dashboardTask = DashboardApiClient.GetStatsAsync();
            var aiTask = AiApiClient.GetDashboardAsync();

            await Task.WhenAll(dashboardTask, aiTask);

            var dashboardResponse = dashboardTask.Result;
            var aiResponse = aiTask.Result;

            var totalBorrowers = dashboardResponse is { Success: true, Data: not null }
                ? dashboardResponse.Data.TotalKycVerifiedUsers
                : 0;

            var alertSummary = aiResponse is { Success: true, Data: not null }
                ? aiResponse.Data.RecentAlerts
                : new AlertSummaryDto();

            var anomaliesDetected = alertSummary.TotalActiveAlerts;
            var criticalAlerts = alertSummary.HighSeverity;

            stats = new AggregateStatsModel(
                AverageIncome: 0m,
                AverageSavingsRate: 0m,
                TotalBorrowers: totalBorrowers,
                AnomaliesDetected: anomaliesDetected,
                CriticalAlerts: criticalAlerts);

            // Distribution charts — no aggregate-analytics endpoint yet, so render
            // empty labelled buckets. These light up automatically once the API is
            // wired to return binned income/expense/savings distributions.
            incomeLabels = ["< ₹20K", "₹20K–40K", "₹40K–60K", "₹60K–80K", "₹80K–1L", "₹1L+"];
            incomeChartSeries =
            [
                new ChartSeries { Name = "Borrowers", Data = new double[incomeLabels.Length] }
            ];

            expenseLabels = ["Rent", "Food", "Utilities", "Transport", "Medical", "Education", "Others"];
            expenseData = new double[expenseLabels.Length];

            savingsLabels = ["0–10%", "10–20%", "20–30%", "30–40%", "40%+"];
            savingsChartSeries =
            [
                new ChartSeries { Name = "Borrowers", Data = new double[savingsLabels.Length] }
            ];

            // Per-borrower anomaly alert listing is not exposed at admin level yet.
            // Keep the list empty so the table renders its NoRecords state honestly.
            anomalyAlerts = [];
            fraudIndicators = [];

            // Surface any non-fatal issues without overriding successfully-loaded stats.
            if (dashboardResponse is { Success: false })
            {
                errorMessage = dashboardResponse.Message;
            }
            else if (aiResponse is { Success: false })
            {
                errorMessage = aiResponse.Message;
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

    private void HandleReviewAnomaly(AnomalyAlertModel alert)
    {
        var index = anomalyAlerts.FindIndex(a => a.Id == alert.Id);
        if (index >= 0)
        {
            anomalyAlerts[index] = alert with { Status = "Done" };
            Snackbar.Add($"Anomaly for {alert.BorrowerName} marked as reviewed.", Severity.Success);
            StateHasChanged();
        }
    }

    private void HandleViewAffectedBorrowers()
    {
        NavigationManager.NavigateTo("/admin/users");
    }

    private static Color GetSeverityColor(string severity) => severity switch
    {
        "Critical" => Color.Error,
        "High" => Color.Warning,
        "Medium" => Color.Info,
        "Low" => Color.Default,
        _ => Color.Default
    };

    private static string GetSeverityIcon(string severity) => severity switch
    {
        "Critical" => Icons.Material.Filled.Error,
        "High" => Icons.Material.Filled.WarningAmber,
        "Medium" => Icons.Material.Filled.Info,
        "Low" => Icons.Material.Filled.CheckCircle,
        _ => Icons.Material.Filled.HelpOutline
    };

    private static Color GetStatusColor(string status) => status switch
    {
        "Done" => Color.Success,
        "Review" => Color.Warning,
        _ => Color.Default
    };

    private record AggregateStatsModel(
        decimal AverageIncome,
        decimal AverageSavingsRate,
        int TotalBorrowers,
        int AnomaliesDetected,
        int CriticalAlerts);

    private record AnomalyAlertModel(
        Guid Id,
        string Severity,
        string BorrowerName,
        decimal Amount,
        string Type,
        DateTime DetectedAt,
        string Status);

    private record FraudIndicatorModel(
        string Description,
        int AffectedCount);
}
