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

    /// <summary>Tracks the log we most recently loaded so we can detect route changes.</summary>
    private Guid loadedLogId;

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
    /// <remarks>
    /// All loading happens in <see cref="OnParametersSetAsync"/> so that
    /// navigating between <c>/admin/financial-statements/{A}</c> and
    /// <c>/admin/financial-statements/{B}</c> while Blazor reuses the same
    /// component instance still triggers a reload. Without this, a previously
    /// loaded statement would continue rendering under the new URL.
    /// </remarks>
    protected override async Task OnParametersSetAsync()
    {
        if (LogId == Guid.Empty || LogId == loadedLogId)
            return;

        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        var requestedLogId = LogId;
        loadedLogId = requestedLogId;

        isLoading = true;
        errorMessage = null;
        // Clear previous statement so the UI doesn't briefly show stale data
        // for the old log while the new one is being fetched.
        statement = null;
        incomeBreakdown = [];
        expenseBreakdown = [];
        StateHasChanged();

        try
        {
            var response = await AdminAnalyticsApiClient.GetFinancialStatementAsync(requestedLogId);

            // Guard against the user navigating to another log while this
            // request was still in flight. Data/error is only committed for
            // the currently-displayed log; a fresh LoadAsync for the new
            // LogId will have already reset isLoading/statement.
            if (requestedLogId != LogId)
                return;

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
        catch (Exception ex) when (requestedLogId == LogId)
        {
            errorMessage = $"An error occurred: {ex.Message}";
        }
        finally
        {
            // Always clear the spinner — leaving isLoading=true stuck would be
            // worse than a one-frame flicker, and the fresh LoadAsync call for
            // the new LogId will immediately re-set it to true if needed.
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
