using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace VelocityCredit.Ui.Pages;

/// <summary>
/// Admin Log Analyzer page.
/// Displays aggregate financial analytics, anomaly alerts, and fraud indicators
/// using mock data with realistic Indian financial context.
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
            await Task.Delay(300);

            stats = new AggregateStatsModel(
                AverageIncome: 65_400m,
                AverageSavingsRate: 18.3m,
                TotalBorrowers: 892,
                AnomaliesDetected: 47,
                CriticalAlerts: 5);

            // Income Distribution
            incomeLabels = ["< ₹20K", "₹20K–40K", "₹40K–60K", "₹60K–80K", "₹80K–1L", "₹1L+"];
            incomeChartSeries =
            [
                new ChartSeries { Name = "Borrowers", Data = [78, 185, 264, 198, 112, 55] }
            ];

            // Expense Categories
            expenseLabels = ["Rent", "Food", "Utilities", "Transport", "Medical", "Education", "Others"];
            expenseData = [32.5, 22.0, 12.5, 10.0, 8.5, 7.0, 7.5];

            // Savings Rate Distribution
            savingsLabels = ["0–10%", "10–20%", "20–30%", "30–40%", "40%+"];
            savingsChartSeries =
            [
                new ChartSeries { Name = "Borrowers", Data = [142, 298, 256, 134, 62] }
            ];

            var now = DateTime.UtcNow;
            anomalyAlerts =
            [
                new AnomalyAlertModel(Guid.NewGuid(), "Critical", "Amit Patel", 4_85_000m,
                    "Sudden large deposit", now.AddDays(-2), "Review"),
                new AnomalyAlertModel(Guid.NewGuid(), "High", "Priya Singh", 1_20_000m,
                    "Income mismatch", now.AddDays(-5), "Review"),
                new AnomalyAlertModel(Guid.NewGuid(), "Medium", "Vikram Reddy", 75_000m,
                    "Duplicate transaction", now.AddDays(-8), "Done"),
                new AnomalyAlertModel(Guid.NewGuid(), "Critical", "Neha Gupta", 3_50_000m,
                    "Circular fund transfer", now.AddDays(-1), "Review"),
                new AnomalyAlertModel(Guid.NewGuid(), "High", "Suresh Mehta", 2_10_000m,
                    "Unusual withdrawal pattern", now.AddDays(-3), "Review")
            ];

            fraudIndicators =
            [
                new FraudIndicatorModel(
                    "Multiple loan applications from same IP address within 24 hours", 12),
                new FraudIndicatorModel(
                    "Income declared ₹80K+ but average account balance below ₹5,000", 8),
                new FraudIndicatorModel(
                    "Circular transfers detected between linked accounts before application", 3)
            ];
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
