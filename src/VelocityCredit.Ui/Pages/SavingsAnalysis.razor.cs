using System.Text.Json;
using Microsoft.AspNetCore.Components;
using MudBlazor;
using VelocityCredit.ApiClient.Services;
using VelocityCredit.Contracts.Analytics;

namespace VelocityCredit.Ui.Pages;

/// <summary>
/// Detailed savings analysis page showing savings rate, income vs expenses comparison,
/// monthly savings trend, and contextual savings tips.
/// Route: /analytics/logs/{LogId}/savings
/// </summary>
public partial class SavingsAnalysis : ComponentBase
{
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    private SavingsAnalysisDto? analysis;
    private bool isLoading = true;
    private string? errorMessage;
    private List<MonthlyEntry> monthlyTrend = [];
    private List<BreadcrumbItem> breadcrumbs = [];

    /// <summary>Gets or sets the transaction log ID from the route.</summary>
    [Parameter]
    public Guid LogId { get; set; }

    /// <summary>Gets or sets the analytics API client.</summary>
    [Inject]
    public IAnalyticsApiClient AnalyticsApiClient { get; set; } = default!;

    /// <summary>Gets or sets the navigation manager.</summary>
    [Inject]
    public NavigationManager NavigationManager { get; set; } = default!;

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        breadcrumbs =
        [
            new BreadcrumbItem("Analytics", href: null, disabled: true),
            new BreadcrumbItem("Statement", href: $"/analytics/logs/{LogId}/statement"),
            new BreadcrumbItem("Savings Analysis", href: null, disabled: true)
        ];

        await LoadAnalysisAsync();
    }

    private async Task LoadAnalysisAsync()
    {
        isLoading = true;
        errorMessage = null;

        try
        {
            var response = await AnalyticsApiClient.GetSavingsAnalysisAsync(LogId);

            if (response.Success && response.Data is not null)
            {
                analysis = response.Data;
                monthlyTrend = ParseMonthlyTrend(analysis.MonthlySavingsTrend);
            }
            else
            {
                errorMessage = response.Message ?? "Failed to load savings analysis.";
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

    /// <summary>Parses a JSON array string into a list of monthly savings entries.</summary>
    private static List<MonthlyEntry> ParseMonthlyTrend(string json)
    {
        try
        {
            var items = JsonSerializer.Deserialize<List<MonthlyTrendItem>>(json, JsonOpts);
            return items?.Select(i => new MonthlyEntry(i.Month, i.Amount)).ToList() ?? [];
        }
        catch
        {
            return [];
        }
    }

    /// <summary>Returns the gradient CSS for the savings rate hero based on the rate value.</summary>
    private static string GetSavingsRateGradient(decimal rate) => rate switch
    {
        > 30m => "linear-gradient(135deg, #2e7d32, #43a047)",
        > 15m => "linear-gradient(135deg, #f9a825, #fdd835)",
        > 5m  => "linear-gradient(135deg, #ef6c00, #fb8c00)",
        _     => "linear-gradient(135deg, #c62828, #e53935)"
    };

    /// <summary>Returns the MudBlazor color for the savings rate.</summary>
    private static Color GetSavingsRateColor(decimal rate) => rate switch
    {
        > 30m => Color.Success,
        > 15m => Color.Warning,
        > 5m  => Color.Warning,
        _     => Color.Error
    };

    /// <summary>Returns a display label for the savings rate category.</summary>
    private static string GetSavingsRateLabel(string category) => category.ToUpperInvariant() switch
    {
        "EXCELLENT"     => "🌟 Excellent",
        "GOOD"          => "👍 Good",
        "BELOW AVERAGE" => "⚠️ Below Average",
        "LOW"           => "🔻 Low",
        _               => category
    };

    /// <summary>Returns contextual savings advice based on the rate.</summary>
    private static string GetPrimaryTip(decimal rate) => rate switch
    {
        < 5m  => "Your savings rate is low. Consider reducing discretionary spending and reviewing subscriptions.",
        < 15m => "Try setting up auto-transfers to savings on salary day to build consistency.",
        < 30m => "Good savings rate! Consider investing surplus in mutual funds or fixed deposits.",
        _     => "Excellent! You're saving well. Explore investment options for long-term wealth growth."
    };

    /// <summary>Intermediate model for JSON deserialization of monthly trend items.</summary>
    private sealed class MonthlyTrendItem
    {
        public string Month { get; set; } = string.Empty;
        public decimal Amount { get; set; }
    }

    /// <summary>Represents a single month-amount entry for the savings trend.</summary>
    private sealed record MonthlyEntry(string Month, decimal Amount);
}
