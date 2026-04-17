using Microsoft.AspNetCore.Components;
using MudBlazor;
using VelocityCredit.AdminApiClient.Services;
using VelocityCredit.AdminUi.Components;
using VelocityCredit.Contracts.Analytics;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.AdminUi.Pages;

/// <summary>
/// Admin financial statements index page — pick a borrower on the left, list
/// their uploaded bank statements on the right. Clicking a parsed log opens
/// the detailed statement page.
/// Route: /admin/financial-statements
/// </summary>
public partial class AdminFinancialStatements : ComponentBase, IDisposable
{
    // Borrower panel
    private string? borrowerSearch;
    private List<BorrowerSummaryDto> borrowers = [];
    private bool isBorrowerLoading;
    private string? borrowerError;
    private CancellationTokenSource? searchCts;

    // Selected borrower + logs
    private BorrowerSummaryDto? selectedBorrower;
    private List<TransactionLogSummaryDto> logs = [];
    private bool isLogsLoading;
    private string? logsError;
    private CancellationTokenSource? logsCts;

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
    protected override async Task OnInitializedAsync() => await LoadBorrowersAsync();

    private async Task LoadBorrowersAsync()
    {
        // Cancel and dispose any in-flight borrower search so overlapping
        // responses can't clobber a newer one, and we don't leak CTS timers.
        var previous = searchCts;
        var cts = new CancellationTokenSource();
        searchCts = cts;
        previous?.Cancel();
        previous?.Dispose();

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
                cancellationToken: cts.Token);

            if (cts.IsCancellationRequested)
                return; // superseded by newer search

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
            return;
        }
        catch (Exception ex) when (!cts.IsCancellationRequested)
        {
            borrowerError = $"Error loading borrowers: {ex.Message}";
            borrowers = [];
        }
        finally
        {
            if (!cts.IsCancellationRequested)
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

        // Capture the borrower we're loading for so that a slow response for a
        // previously-selected borrower can't overwrite the logs after the user
        // has already clicked another one. We also cancel+dispose the previous
        // CTS to release its timer.
        var targetBorrowerId = selectedBorrower.Id;
        var previous = logsCts;
        var cts = new CancellationTokenSource();
        logsCts = cts;
        previous?.Cancel();
        previous?.Dispose();

        isLogsLoading = true;
        logsError = null;
        logs = [];
        StateHasChanged();

        try
        {
            var response = await AdminAnalyticsApiClient.GetBorrowerFinancialStatementsAsync(
                targetBorrowerId, pageNumber: 1, pageSize: 50, cancellationToken: cts.Token);

            // Drop the response if either the request was superseded or the
            // user has since selected a different borrower.
            if (cts.IsCancellationRequested || selectedBorrower?.Id != targetBorrowerId)
                return;

            if (response is { Success: true, Data: not null })
            {
                logs = response.Data.Items.ToList();
            }
            else
            {
                logsError = response.Message ?? "Failed to load transaction logs.";
            }
        }
        catch (OperationCanceledException)
        {
            // Superseded by newer selection — ignore.
            return;
        }
        catch (Exception ex) when (!cts.IsCancellationRequested && selectedBorrower?.Id == targetBorrowerId)
        {
            logsError = $"Error loading logs: {ex.Message}";
        }
        finally
        {
            if (!cts.IsCancellationRequested && selectedBorrower?.Id == targetBorrowerId)
            {
                isLogsLoading = false;
                StateHasChanged();
            }
        }
    }

    private void HandleLogRowClick(TableRowClickEventArgs<TransactionLogSummaryDto> args)
    {
        if (args.Item is null)
            return;

        // Only logs with a generated statement can be opened.
        if (!ParseStatusDisplay.HasStatement(args.Item.ParseStatus))
            return;

        NavigationManager.NavigateTo($"/admin/financial-statements/{args.Item.Id}");
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Disposes the CTS objects used to cancel in-flight borrower search and
    /// transaction-log requests.
    /// </summary>
    protected virtual void Dispose(bool disposing)
    {
        if (!disposing)
            return;

        searchCts?.Cancel();
        searchCts?.Dispose();
        searchCts = null;

        logsCts?.Cancel();
        logsCts?.Dispose();
        logsCts = null;
    }
}
