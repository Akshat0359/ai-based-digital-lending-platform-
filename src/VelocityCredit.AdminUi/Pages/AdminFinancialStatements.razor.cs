using Microsoft.AspNetCore.Components;
using MudBlazor;
using VelocityCredit.AdminApiClient.Services;
using VelocityCredit.Contracts.Analytics;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.AdminUi.Pages;

/// <summary>
/// Admin financial statements index page — pick a borrower on the left, list
/// their uploaded bank statements on the right. Clicking a successful log
/// opens the detailed statement page.
/// Route: /admin/financial-statements
/// </summary>
public partial class AdminFinancialStatements : ComponentBase, IDisposable
{
    // Borrower panel
    private string? borrowerSearch;
    private List<BorrowerSummaryDto> borrowers = [];
    private bool isBorrowerLoading;
    private string? borrowerError;

    // Selected borrower + logs
    private BorrowerSummaryDto? selectedBorrower;
    private List<TransactionLogSummaryDto> logs = [];
    private bool isLogsLoading;
    private string? logsError;

    private CancellationTokenSource? searchCts;

    /// <summary>Gets or sets the admin borrowers API client.</summary>
    [Inject]
    public IAdminBorrowersApiClient AdminBorrowersApiClient { get; set; } = default!;

    /// <summary>Gets or sets the admin analytics API client.</summary>
    [Inject]
    public IAdminAnalyticsApiClient AdminAnalyticsApiClient { get; set; } = default!;

    /// <summary>Gets or sets the navigation manager.</summary>
    [Inject]
    public NavigationManager NavigationManager { get; set; } = default!;

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        await LoadBorrowersAsync();
    }

    private async Task LoadBorrowersAsync()
    {
        // Cancel in-flight search to avoid races when the user types quickly.
        searchCts?.Cancel();
        searchCts = new CancellationTokenSource();
        var ct = searchCts.Token;

        isBorrowerLoading = true;
        borrowerError = null;
        StateHasChanged();

        try
        {
            var response = await AdminBorrowersApiClient.GetBorrowersAsync(
                kycStatus: null,
                search: borrowerSearch,
                pageNumber: 1,
                pageSize: 25,
                cancellationToken: ct);

            if (response is { Success: true, Data: not null })
            {
                borrowers = response.Data.Items.ToList();
            }
            else
            {
                borrowers = [];
                borrowerError = response.Message ?? "Failed to load borrowers.";
            }
        }
        catch (OperationCanceledException)
        {
            // Superseded by newer search — ignore.
        }
        catch (Exception ex)
        {
            borrowerError = $"Error loading borrowers: {ex.Message}";
            borrowers = [];
        }
        finally
        {
            if (!ct.IsCancellationRequested)
            {
                isBorrowerLoading = false;
                StateHasChanged();
            }
        }
    }

    private async Task HandleBorrowerSearchChanged(string? value)
    {
        borrowerSearch = value;
        await LoadBorrowersAsync();
    }

    private async Task SelectBorrower(BorrowerSummaryDto b)
    {
        selectedBorrower = b;
        await LoadLogsAsync();
    }

    private async Task LoadLogsAsync()
    {
        if (selectedBorrower is null)
            return;

        isLogsLoading = true;
        logsError = null;
        logs = [];
        StateHasChanged();

        try
        {
            var response = await AdminAnalyticsApiClient.GetBorrowerFinancialStatementsAsync(
                selectedBorrower.Id, pageNumber: 1, pageSize: 50);

            if (response is { Success: true, Data: not null })
            {
                logs = response.Data.Items.ToList();
            }
            else
            {
                logsError = response.Message ?? "Failed to load transaction logs.";
            }
        }
        catch (Exception ex)
        {
            logsError = $"Error loading logs: {ex.Message}";
        }
        finally
        {
            isLogsLoading = false;
            StateHasChanged();
        }
    }

    private void HandleLogRowClick(TableRowClickEventArgs<TransactionLogSummaryDto> args)
    {
        if (args.Item is null)
            return;

        // Only logs with a generated statement can be opened. Parsed and
        // PartiallyParsed both produce a statement; Pending/Parsing/Failed do not.
        if (args.Item.ParseStatus != ParseStatus.Parsed
            && args.Item.ParseStatus != ParseStatus.PartiallyParsed)
        {
            return;
        }

        NavigationManager.NavigateTo($"/admin/financial-statements/{args.Item.Id}");
    }

    internal static Color GetParseStatusColor(ParseStatus status) => status switch
    {
        ParseStatus.Pending => Color.Default,
        ParseStatus.Parsing => Color.Info,
        ParseStatus.Parsed => Color.Success,
        ParseStatus.PartiallyParsed => Color.Warning,
        ParseStatus.Failed => Color.Error,
        _ => Color.Default
    };

    internal static string GetParseStatusIcon(ParseStatus status) => status switch
    {
        ParseStatus.Pending => Icons.Material.Filled.HourglassEmpty,
        ParseStatus.Parsing => Icons.Material.Filled.Sync,
        ParseStatus.Parsed => Icons.Material.Filled.CheckCircle,
        ParseStatus.PartiallyParsed => Icons.Material.Filled.WarningAmber,
        ParseStatus.Failed => Icons.Material.Filled.Error,
        _ => Icons.Material.Filled.Help
    };

    /// <inheritdoc/>
    public void Dispose()
    {
        searchCts?.Cancel();
        searchCts?.Dispose();
        searchCts = null;
        GC.SuppressFinalize(this);
    }
}
