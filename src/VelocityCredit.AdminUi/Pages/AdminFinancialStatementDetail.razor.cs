using System.Text.Json;
using Microsoft.AspNetCore.Components;
using VelocityCredit.AdminApiClient.Services;
using VelocityCredit.Contracts.Analytics;

namespace VelocityCredit.AdminUi.Pages;

/// <summary>
/// Admin financial-statement detail page — renders the parsed income/expense
/// breakdown, savings rate, transaction count and stability score for a given
/// transaction-log ID.
/// Route: /admin/financial-statements/{LogId}
/// </summary>
public partial class AdminFinancialStatementDetail : ComponentBase
{
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    private FinancialStatementDto? statement;
    private bool isLoading = true;
    private string? errorMessage;
    private Dictionary<string, decimal> incomeBreakdown = [];
    private Dictionary<string, decimal> expenseBreakdown = [];

    /// <summary>The transaction-log ID from the route.</summary>
    [Parameter]
    public Guid LogId { get; set; }

    /// <summary>Gets or sets the admin analytics API client.</summary>
    [Inject]
    public IAdminAnalyticsApiClient AdminAnalyticsApiClient { get; set; } = default!;

    /// <summary>Gets or sets the navigation manager.</summary>
    [Inject]
    public NavigationManager NavigationManager { get; set; } = default!;

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync() => await LoadAsync();

    /// <inheritdoc/>
    protected override async Task OnParametersSetAsync()
    {
        if (statement is not null && LogId != Guid.Empty)
        {
            // No-op — parameter hasn't changed materially; OnInitializedAsync already loaded it.
            // If the user navigates to another detail URL Blazor re-initialises the page.
            await Task.CompletedTask;
        }
    }

    private async Task LoadAsync()
    {
        isLoading = true;
        errorMessage = null;

        try
        {
            var response = await AdminAnalyticsApiClient.GetFinancialStatementAsync(LogId);
            if (response is { Success: true, Data: not null })
            {
                statement = response.Data;
                incomeBreakdown = ParseBreakdown(statement.IncomeBreakdown);
                expenseBreakdown = ParseBreakdown(statement.ExpenseBreakdown);
            }
            else
            {
                errorMessage = response.Message ?? "Financial statement not found.";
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

    private void NavigateBack() => NavigationManager.NavigateTo("/admin/financial-statements");

    private static Dictionary<string, decimal> ParseBreakdown(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return [];
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, decimal>>(json, JsonOpts) ?? [];
        }
        catch
        {
            return [];
        }
    }

    private static string GetSavingsRateLabel(decimal rate) => rate switch
    {
        > 30m => "Excellent",
        > 15m => "Good",
        > 5m => "Below average",
        _ => "Low"
    };

    private static int GetPercentage(decimal value, decimal total)
        => total > 0 ? (int)Math.Round(value / total * 100) : 0;
}
