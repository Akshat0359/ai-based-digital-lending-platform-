using System.Text.Json;
using Microsoft.AspNetCore.Components;
using MudBlazor;
using VelocityCredit.ApiClient.Services;
using VelocityCredit.Contracts.Analytics;

namespace VelocityCredit.Ui.Pages;

/// <summary>
/// Detailed expense analysis page showing total expenses, recurring expenses,
/// top categories, expense breakdown, and monthly trend data.
/// Route: /analytics/logs/{LogId}/expenses
/// </summary>
public partial class ExpenseAnalysis : ComponentBase
{
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    private ExpenseAnalysisDto? analysis;
    private bool isLoading = true;
    private string? errorMessage;
    private Dictionary<string, decimal> expenseBreakdown = [];
    private List<CategoryEntry> topCategories = [];
    private List<MonthlyEntry> monthlyTrend = [];
    private int recurringPercentage;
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
            new BreadcrumbItem("Expense Analysis", href: null, disabled: true)
        ];

        await LoadAnalysisAsync();
    }

    private async Task LoadAnalysisAsync()
    {
        isLoading = true;
        errorMessage = null;

        try
        {
            var response = await AnalyticsApiClient.GetExpenseAnalysisAsync(LogId);

            if (response.Success && response.Data is not null)
            {
                analysis = response.Data;
                expenseBreakdown = ParseBreakdown(analysis.ExpenseBreakdown);
                topCategories = ParseTopCategories(analysis.TopExpenseCategories);
                monthlyTrend = ParseMonthlyTrend(analysis.MonthlyExpenseTrend);
                recurringPercentage = GetPercentage(
                    analysis.RecurringExpenseTotal ?? 0m,
                    analysis.TotalExpenses);
            }
            else
            {
                errorMessage = response.Message ?? "Failed to load expense analysis.";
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

    /// <summary>Parses a JSON string into a category-amount dictionary.</summary>
    private static Dictionary<string, decimal> ParseBreakdown(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, decimal>>(json, JsonOpts) ?? [];
        }
        catch
        {
            return [];
        }
    }

    /// <summary>Parses a JSON array string into a list of top expense categories.</summary>
    private static List<CategoryEntry> ParseTopCategories(string json)
    {
        try
        {
            var items = JsonSerializer.Deserialize<List<CategoryItem>>(json, JsonOpts);
            return items?.Select(i => new CategoryEntry(i.Category, i.Amount)).ToList() ?? [];
        }
        catch
        {
            return [];
        }
    }

    /// <summary>Parses a JSON array string into a list of monthly entries.</summary>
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

    /// <summary>Calculates the percentage a value represents of a total.</summary>
    private static int GetPercentage(decimal value, decimal total)
        => total > 0 ? (int)Math.Round(value / total * 100) : 0;

    /// <summary>Intermediate model for JSON deserialization of top expense category items.</summary>
    private sealed class CategoryItem
    {
        public string Category { get; set; } = string.Empty;
        public decimal Amount { get; set; }
    }

    /// <summary>Intermediate model for JSON deserialization of monthly trend items.</summary>
    private sealed class MonthlyTrendItem
    {
        public string Month { get; set; } = string.Empty;
        public decimal Amount { get; set; }
    }

    /// <summary>Represents a single top expense category with its amount.</summary>
    private sealed record CategoryEntry(string Category, decimal Amount);

    /// <summary>Represents a single month-amount entry for the expense trend.</summary>
    private sealed record MonthlyEntry(string Month, decimal Amount);
}
