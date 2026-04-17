using Microsoft.AspNetCore.Components;
using MudBlazor;
using VelocityCredit.ApiClient.Services;
using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;
using IAdminApplicationsApiClient = VelocityCredit.AdminApiClient.Services.IAdminApplicationsApiClient;

namespace VelocityCredit.AdminUi.Pages;

/// <summary>
/// Admin applications queue page with filtering, sorting, pagination, and batch actions.
/// </summary>
public partial class AdminApplicationsQueue : ComponentBase
{
    private HashSet<LoanApplicationSummaryDto> selectedApplications = new();
    private ApplicationStatus? statusFilter;
    private DateRange? dateRange;
    private decimal? minAmount;
    private decimal? maxAmount;
    private bool isLoading;
    private bool isBatchProcessing;
    private string? errorMessage;
    private MudTable<LoanApplicationSummaryDto> table = null!;

    /// <summary>Gets or sets the loan applications API client.</summary>
    [Inject]
    public ILoanApplicationsApiClient ApplicationsApiClient { get; set; } = default!;

    /// <summary>Gets or sets the admin applications API client.</summary>
    [Inject]
    public IAdminApplicationsApiClient AdminApplicationsApiClient { get; set; } = default!;

    /// <summary>Gets or sets the navigation manager.</summary>
    [Inject]
    public NavigationManager NavigationManager { get; set; } = default!;

    /// <summary>Gets or sets the snackbar service.</summary>
    [Inject]
    public ISnackbar Snackbar { get; set; } = default!;

    /// <summary>Gets or sets the dialog service.</summary>
    [Inject]
    public IDialogService DialogService { get; set; } = default!;

    /// <summary>
    /// Server-side data callback for MudTable. Translates table state into API parameters.
    /// </summary>
    private async Task<TableData<LoanApplicationSummaryDto>> ServerReload(TableState state, CancellationToken ct)
    {
        isLoading = true;
        errorMessage = null;

        try
        {
            var sortBy = state.SortLabel;
            var ascending = state.SortDirection != SortDirection.Descending;
            var pageNumber = state.Page + 1; // MudTable is 0-based, API is 1-based

            var response = await ApplicationsApiClient.GetApplicationsAsync(
                status: statusFilter,
                dateFrom: dateRange?.Start,
                dateTo: dateRange?.End,
                minAmount: minAmount,
                maxAmount: maxAmount,
                sortBy: sortBy,
                ascending: ascending,
                pageNumber: pageNumber,
                pageSize: state.PageSize,
                cancellationToken: ct);

            if (response is { Success: true, Data: not null })
            {
                return new TableData<LoanApplicationSummaryDto>
                {
                    Items = response.Data.Items,
                    TotalItems = response.Data.TotalCount
                };
            }

            errorMessage = response.Message ?? "Failed to load applications.";
            return new TableData<LoanApplicationSummaryDto>
            {
                Items = Array.Empty<LoanApplicationSummaryDto>(),
                TotalItems = 0
            };
        }
        catch (Exception ex)
        {
            errorMessage = $"Error loading applications: {ex.Message}";
            return new TableData<LoanApplicationSummaryDto>
            {
                Items = Array.Empty<LoanApplicationSummaryDto>(),
                TotalItems = 0
            };
        }
        finally
        {
            isLoading = false;
        }
    }

    private async Task HandleStatusFilterChanged(ApplicationStatus? value)
    {
        statusFilter = value;
        selectedApplications.Clear();
        await table.ReloadServerData();
    }

    private async Task HandleDateRangeChanged(DateRange? value)
    {
        dateRange = value;
        selectedApplications.Clear();
        await table.ReloadServerData();
    }

    private async Task HandleMinAmountChanged(decimal? value)
    {
        minAmount = value;
        selectedApplications.Clear();
        await table.ReloadServerData();
    }

    private async Task HandleMaxAmountChanged(decimal? value)
    {
        maxAmount = value;
        selectedApplications.Clear();
        await table.ReloadServerData();
    }

    private async Task ClearFilters()
    {
        statusFilter = null;
        dateRange = null;
        minAmount = null;
        maxAmount = null;
        selectedApplications.Clear();
        await table.ReloadServerData();
    }

    private void HandleRowClick(TableRowClickEventArgs<LoanApplicationSummaryDto> args)
    {
        if (args.Item is not null)
        {
            NavigationManager.NavigateTo($"/admin/applications/{args.Item.Id}");
        }
    }

    private async Task HandleBatchApprove()
    {
        var ids = selectedApplications.Select(a => a.Id).ToList();
        var confirm = await DialogService.ShowMessageBox(
            "Confirm Batch Approve",
            $"Are you sure you want to approve {ids.Count} application(s)?",
            yesText: "Approve",
            cancelText: "Cancel");

        if (confirm != true)
            return;

        await ExecuteBatchReview(ids, ApplicationReviewDecision.Approve, notes: null);
    }

    private async Task HandleBatchReject()
    {
        var ids = selectedApplications.Select(a => a.Id).ToList();

        var parameters = new DialogParameters<RejectReasonDialog>
        {
            { x => x.ApplicationCount, ids.Count }
        };

        var dialog = await DialogService.ShowAsync<RejectReasonDialog>(
            "Reject Applications",
            parameters,
            new DialogOptions
            {
                MaxWidth = MaxWidth.Small,
                FullWidth = true,
                CloseButton = true
            });

        var result = await dialog.Result;
        if (result is null || result.Canceled)
            return;

        var reason = result.Data as string;
        await ExecuteBatchReview(ids, ApplicationReviewDecision.Reject, notes: reason);
    }

    private async Task ExecuteBatchReview(
        List<Guid> applicationIds,
        ApplicationReviewDecision decision,
        string? notes)
    {
        isBatchProcessing = true;
        StateHasChanged();

        try
        {
            var request = new BatchReviewRequest
            {
                ApplicationIds = applicationIds,
                Decision = decision,
                Notes = notes
            };

            var response = await AdminApplicationsApiClient.BatchReviewAsync(request);

            if (response is { Success: true, Data: not null })
            {
                var data = response.Data;
                var severity = data.Failed > 0 ? Severity.Warning : Severity.Success;
                Snackbar.Add(
                    $"{data.Succeeded} of {data.TotalRequested} application(s) {decision.ToString().ToLowerInvariant()}ed successfully." +
                    (data.Failed > 0 ? $" {data.Failed} failed." : string.Empty),
                    severity);
            }
            else
            {
                Snackbar.Add(response.Message ?? "Batch operation failed.", Severity.Error);
            }

            selectedApplications.Clear();
            await table.ReloadServerData();
        }
        catch (Exception ex)
        {
            Snackbar.Add($"Batch operation error: {ex.Message}", Severity.Error);
        }
        finally
        {
            isBatchProcessing = false;
            StateHasChanged();
        }
    }

    internal static Color GetStatusColor(ApplicationStatus status) => status switch
    {
        ApplicationStatus.Draft => Color.Default,
        ApplicationStatus.Submitted => Color.Info,
        ApplicationStatus.UnderReview => Color.Warning,
        ApplicationStatus.Approved => Color.Success,
        ApplicationStatus.Rejected => Color.Error,
        ApplicationStatus.Cancelled => Color.Dark,
        ApplicationStatus.Expired => Color.Secondary,
        _ => Color.Default
    };

    internal static string GetStatusIcon(ApplicationStatus status) => status switch
    {
        ApplicationStatus.Draft => Icons.Material.Filled.Edit,
        ApplicationStatus.Submitted => Icons.Material.Filled.Send,
        ApplicationStatus.UnderReview => Icons.Material.Filled.RateReview,
        ApplicationStatus.Approved => Icons.Material.Filled.CheckCircle,
        ApplicationStatus.Rejected => Icons.Material.Filled.Cancel,
        ApplicationStatus.Cancelled => Icons.Material.Filled.Block,
        ApplicationStatus.Expired => Icons.Material.Filled.TimerOff,
        _ => Icons.Material.Filled.Help
    };

    internal static string FormatAmount(decimal amount)
    {
        return amount switch
        {
            >= 1_00_00_000m => $"₹{amount / 1_00_00_000m:F2} Cr",
            >= 1_00_000m => $"₹{amount / 1_00_000m:F2} L",
            _ => $"₹{amount:N0}"
        };
    }
}
