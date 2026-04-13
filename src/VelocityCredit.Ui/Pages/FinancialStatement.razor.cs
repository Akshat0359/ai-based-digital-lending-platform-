using System.Text.Json;
using Microsoft.AspNetCore.Components;
using MudBlazor;
using VelocityCredit.ApiClient.Services;
using VelocityCredit.Contracts.Analytics;

namespace VelocityCredit.Ui.Pages;

/// <summary>
/// Dashboard-style financial overview page showing income, expenses, savings,
/// and category breakdowns derived from a parsed bank statement.
/// Route: /analytics/logs/{LogId}/statement
/// </summary>
public partial class FinancialStatement : ComponentBase
{
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    private FinancialStatementDto? statement;
    private bool isLoading = true;
    private string? errorMessage;
    private Dictionary<string, decimal> incomeBreakdown = [];
    private Dictionary<string, decimal> expenseBreakdown = [];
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

    /// <summary>Gets or sets the snackbar service.</summary>
    [Inject]
    public ISnackbar Snackbar { get; set; } = default!;

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        breadcrumbs =
        [
            new BreadcrumbItem("Analytics", href: null, disabled: true),
            new BreadcrumbItem("Upload", href: "/analytics/upload"),
            new BreadcrumbItem("Financial Statement", href: null, disabled: true)
        ];

        await LoadStatementAsync();
    }

    private async Task LoadStatementAsync()
    {
        isLoading = true;
        errorMessage = null;

        try
        {
            var response = await AnalyticsApiClient.GetFinancialStatementAsync(LogId);

            if (response.Success && response.Data is not null)
            {
                statement = response.Data;
                incomeBreakdown = ParseBreakdown(statement.IncomeBreakdown);
                expenseBreakdown = ParseBreakdown(statement.ExpenseBreakdown);
            }
            else
            {
                errorMessage = response.Message ?? "Failed to load financial statement.";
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

    /// <summary>Returns a human-readable label and colour for the savings rate.</summary>
    private static (string Label, Color Color) GetSavingsRateInfo(decimal rate) => rate switch
    {
        > 30m => ("Excellent", Color.Success),
        > 15m => ("Good", Color.Warning),
        > 5m => ("Below Average", Color.Warning),
        _ => ("Low", Color.Error)
    };

    /// <summary>Calculates the percentage a value represents of a total.</summary>
    private static int GetPercentage(decimal value, decimal total)
        => total > 0 ? (int)Math.Round(value / total * 100) : 0;
}
