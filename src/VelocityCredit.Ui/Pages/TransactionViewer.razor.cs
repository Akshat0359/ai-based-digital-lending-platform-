using Microsoft.AspNetCore.Components;
using MudBlazor;
using VelocityCredit.ApiClient.Services;
using VelocityCredit.Contracts.Analytics;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Ui.Pages;

/// <summary>
/// Data-rich transaction browsing page with filtering and pagination.
/// Route: /analytics/logs/{LogId}/transactions
/// </summary>
public partial class TransactionViewer : ComponentBase
{
    private List<TransactionRecordDto> transactions = [];
    private bool isLoading = true;
    private string? errorMessage;
    private int pageNumber = 1;
    private int pageSize = 20;
    private int totalPages = 1;
    private int totalCount;
    private string? categoryFilter;
    private string? typeFilter;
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
            new BreadcrumbItem("Transactions", href: null, disabled: true)
        ];

        await LoadTransactionsAsync();
    }

    private async Task LoadTransactionsAsync()
    {
        isLoading = true;
        errorMessage = null;

        try
        {
            var response = await AnalyticsApiClient.GetTransactionsAsync(
                LogId,
                category: string.IsNullOrWhiteSpace(categoryFilter) ? null : categoryFilter.Trim(),
                type: typeFilter,
                pageNumber: pageNumber,
                pageSize: pageSize);

            if (response.Success && response.Data is not null)
            {
                transactions = [.. response.Data.Items];
                totalPages = response.Data.TotalPages;
                totalCount = response.Data.TotalCount;
            }
            else
            {
                errorMessage = response.Message ?? "Failed to load transactions.";
                transactions = [];
            }
        }
        catch (Exception ex)
        {
            errorMessage = $"An error occurred: {ex.Message}";
            transactions = [];
        }
        finally
        {
            isLoading = false;
        }
    }

    private async Task ApplyFiltersAsync()
    {
        pageNumber = 1;
        await LoadTransactionsAsync();
    }

    private async Task ClearFiltersAsync()
    {
        categoryFilter = null;
        typeFilter = null;
        pageNumber = 1;
        await LoadTransactionsAsync();
    }

    private async Task OnPageChangedAsync(int page)
    {
        pageNumber = page;
        await LoadTransactionsAsync();
    }

    private static Color GetTransactionTypeColor(TransactionType type) => type switch
    {
        TransactionType.Credit => Color.Success,
        TransactionType.Debit => Color.Error,
        _ => Color.Default
    };

    private static string FormatAmount(TransactionRecordDto txn) => txn.TransactionType switch
    {
        TransactionType.Credit => $"+₹{txn.Amount:N2}",
        TransactionType.Debit => $"-₹{txn.Amount:N2}",
        _ => $"₹{txn.Amount:N2}"
    };

    private static string GetAmountColor(TransactionType type) => type switch
    {
        TransactionType.Credit => "var(--mud-palette-success)",
        TransactionType.Debit => "var(--mud-palette-error)",
        _ => "inherit"
    };
}
