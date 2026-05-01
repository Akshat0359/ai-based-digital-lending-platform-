using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;
using MudBlazor;
using VelocityCredit.AdminApiClient.Services;
using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.AdminUi.Pages;

public partial class AdminReconciliation : ComponentBase
{
    // ════ INJECTED DEPENDENCIES ════

    [Inject] public IAdminReconciliationApiClient ReconciliationApiClient { get; set; } = default!;
    [Inject] public ISnackbar Snackbar { get; set; } = default!;
    [Inject] public IDialogService DialogService { get; set; } = default!;
    [Inject] public IJSRuntime JsRuntime { get; set; } = default!;

    // ════ STATE ════

    private List<ReconciliationReportSummaryDto> reports = [];
    private ReconciliationReportSummaryDto? latestReport;
    private ReconciliationReportDetailDto? selectedReportDetail;
    private Guid? selectedReportId;
    private ReconciliationMatchStatus? itemStatusFilter;

    private bool isLoading = true;
    private bool isRunning;
    private bool isUploading;
    private bool isExporting;
    private string? errorMessage;

    private int reportsPage = 1;
    private int reportsTotalPages = 1;
    private const int ReportsPageSize = 10;

    private int itemsPage = 1;
    private int itemsTotalPages = 1;
    private const int ItemsPageSize = 25;

    private List<VelocityCredit.Contracts.Payments.ReconciliationLaneDto> lanes = [];
    private string? selectedLaneCode; // null = all lanes (UI-only filter, A16)

    // ════ LIFECYCLE ════

    protected override async Task OnInitializedAsync()
    {
        await Task.WhenAll(LoadReportsAsync(), LoadLanesAsync());
    }

    private async Task LoadLanesAsync()
    {
        try
        {
            var response = await ReconciliationApiClient.ListLanesAsync();
            if (response is { Success: true, Data: not null })
            {
                lanes = response.Data;
            }
        }
        catch
        {
            // Lane catalogue is non-critical UX polish; failure to load
            // simply hides the lane dropdown. Phase 03 §23.8.
        }
    }

    // ════ DATA LOADING ════

    private async Task LoadReportsAsync()
    {
        isLoading = reports.Count == 0;
        errorMessage = null;

        try
        {
            var response = await ReconciliationApiClient.GetReportsAsync(reportsPage, ReportsPageSize);

            if (response is { Success: true, Data: not null })
            {
                reports = response.Data.Items.ToList();
                reportsTotalPages = response.Data.TotalPages;
                latestReport = reports.FirstOrDefault();
            }
            else
            {
                errorMessage = response.Message ?? "Failed to load reconciliation reports.";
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

    private async Task HandleReportsPageChanged(int page)
    {
        reportsPage = page;
        await LoadReportsAsync();
    }

    private async Task HandleReportClick(TableRowClickEventArgs<ReconciliationReportSummaryDto> args)
    {
        var report = args.Item;
        if (report is null) return;

        selectedReportId = report.Id;
        itemStatusFilter = null;
        itemsPage = 1;
        await LoadReportDetailAsync();
    }

    private async Task LoadReportDetailAsync()
    {
        if (selectedReportId is null) return;

        try
        {
            var response = await ReconciliationApiClient.GetReportDetailAsync(
                selectedReportId.Value, itemsPage, ItemsPageSize, itemStatusFilter);

            if (response is { Success: true, Data: not null })
            {
                selectedReportDetail = response.Data;
                itemsTotalPages = response.Data.Items.TotalPages;
            }
            else
            {
                Snackbar.Add(response.Message ?? "Failed to load report detail.", Severity.Error);
            }
        }
        catch (Exception ex)
        {
            Snackbar.Add($"Error loading report: {ex.Message}", Severity.Error);
        }
    }

    private async Task HandleItemsPageChanged(int page)
    {
        itemsPage = page;
        await LoadReportDetailAsync();
    }

    private async Task HandleItemStatusFilter(ReconciliationMatchStatus? status)
    {
        itemStatusFilter = status;
        itemsPage = 1;
        await LoadReportDetailAsync();
    }

    /// <summary>
    /// Selects the reconciliation lane to highlight. Phase 03 §23.8 / A16.
    /// The lane dropdown is currently a UI affordance only — items are scoped
    /// per-report; lane membership shows up in the lane label so operators can
    /// jump to the relevant report from the lane chip. A backend lane-scoped
    /// items endpoint is planned for a follow-up phase.
    /// </summary>
    private void HandleLaneFilter(string? laneCode)
    {
        selectedLaneCode = laneCode;
        StateHasChanged();
    }

    // ════ ACTIONS ════

    private async Task HandleRunReconciliation()
    {
        var dialog = await DialogService.ShowAsync<RunReconciliationDialog>(
            "Run Reconciliation",
            new DialogOptions { MaxWidth = MaxWidth.Small, FullWidth = true, CloseButton = true });

        var result = await dialog.Result;
        if (result is null || result.Canceled) return;

        var data = result.Data as RunReconciliationDialogResult;
        if (data is null) return;

        isRunning = true;
        StateHasChanged();

        try
        {
            var request = new RunReconciliationRequest
            {
                PeriodStart = data.PeriodStart,
                PeriodEnd = data.PeriodEnd
            };

            var response = await ReconciliationApiClient.RunReconciliationAsync(request);

            if (response is { Success: true, Data: not null })
            {
                Snackbar.Add("Reconciliation started successfully.", Severity.Success);
                reportsPage = 1;
                await LoadReportsAsync();
            }
            else
            {
                var message = response.Message ?? "Failed to start reconciliation.";
                if (message.Contains("already", StringComparison.OrdinalIgnoreCase)
                    || message.Contains("conflict", StringComparison.OrdinalIgnoreCase))
                {
                    Snackbar.Add("A reconciliation is already in progress. Please wait.", Severity.Warning);
                }
                else
                {
                    Snackbar.Add(message, Severity.Error);
                }
            }
        }
        catch (Exception ex)
        {
            Snackbar.Add($"Error: {ex.Message}", Severity.Error);
        }
        finally
        {
            isRunning = false;
            StateHasChanged();
        }
    }

    private async Task HandleUploadSettlement()
    {
        var dialog = await DialogService.ShowAsync<UploadSettlementDialog>(
            "Upload Settlement File",
            new DialogOptions { MaxWidth = MaxWidth.Small, FullWidth = true, CloseButton = true });

        var result = await dialog.Result;
        if (result is null || result.Canceled) return;

        var data = result.Data as UploadSettlementDialogResult;
        if (data is null) return;

        isUploading = true;
        StateHasChanged();

        try
        {
            await using var stream = data.File.OpenReadStream(maxAllowedSize: 10 * 1024 * 1024);
            var response = await ReconciliationApiClient.UploadSettlementAsync(
                stream, data.File.Name, data.SettlementDate);

            if (response is { Success: true, Data: not null })
            {
                Snackbar.Add(
                    $"Settlement uploaded: {response.Data.ValidRows} of {response.Data.TotalRows} rows processed.",
                    Severity.Success);
            }
            else
            {
                Snackbar.Add(response.Message ?? "Failed to upload settlement.", Severity.Error);
            }
        }
        catch (Exception ex)
        {
            Snackbar.Add($"Upload error: {ex.Message}", Severity.Error);
        }
        finally
        {
            isUploading = false;
            StateHasChanged();
        }
    }

    private async Task HandleExport()
    {
        if (selectedReportId is null)
        {
            Snackbar.Add("Select a report to export.", Severity.Info);
            return;
        }

        isExporting = true;
        StateHasChanged();

        try
        {
            var bytes = await ReconciliationApiClient.ExportReportAsync(selectedReportId.Value);

            var fileName = $"reconciliation-{selectedReportId.Value.ToString()[..8]}.csv";
            await DownloadFileAsync(bytes, fileName, "text/csv");

            Snackbar.Add("Report exported successfully.", Severity.Success);
        }
        catch (Exception ex)
        {
            Snackbar.Add($"Export failed: {ex.Message}", Severity.Error);
        }
        finally
        {
            isExporting = false;
            StateHasChanged();
        }
    }

    private async Task HandleResolveItem(ReconciliationItemDto item, ReconciliationResolution resolution)
    {
        var resolutionLabel = resolution switch
        {
            ReconciliationResolution.ManuallyVerified => "Verify",
            ReconciliationResolution.Ignored => "Ignore",
            ReconciliationResolution.Escalated => "Escalate",
            ReconciliationResolution.RefundInitiated => "Initiate Refund",
            _ => resolution.ToString()
        };

        var parameters = new DialogParameters<ResolveItemDialog>
        {
            { x => x.ItemId, item.Id },
            { x => x.ResolutionType, resolution },
            { x => x.ResolutionLabel, resolutionLabel }
        };

        var dialog = await DialogService.ShowAsync<ResolveItemDialog>(
            $"{resolutionLabel} Item",
            parameters,
            new DialogOptions { MaxWidth = MaxWidth.Small, FullWidth = true, CloseButton = true });

        var result = await dialog.Result;
        if (result is null || result.Canceled) return;

        var notes = result.Data as string;

        try
        {
            var request = new ResolveReconciliationItemRequest
            {
                Resolution = resolution,
                Notes = notes
            };

            var response = await ReconciliationApiClient.ResolveItemAsync(item.Id, request);

            if (response is { Success: true })
            {
                Snackbar.Add($"Item resolved as {resolutionLabel}.", Severity.Success);
                await LoadReportDetailAsync();
            }
            else
            {
                Snackbar.Add(response.Message ?? "Failed to resolve item.", Severity.Error);
            }
        }
        catch (Exception ex)
        {
            Snackbar.Add($"Error: {ex.Message}", Severity.Error);
        }
    }

    private void CloseDetail()
    {
        selectedReportId = null;
        selectedReportDetail = null;
    }

    // ════ JS INTEROP ════

    private async Task DownloadFileAsync(byte[] bytes, string fileName, string contentType)
    {
        await JsRuntime.InvokeVoidAsync("eval", $@"
            (function() {{
                var bytes = atob('{Convert.ToBase64String(bytes)}');
                var ab = new Uint8Array(bytes.length);
                for (var i = 0; i < bytes.length; i++) ab[i] = bytes.charCodeAt(i);
                var blob = new Blob([ab], {{ type: '{contentType}' }});
                var url = URL.createObjectURL(blob);
                var a = document.createElement('a');
                a.href = url; a.download = '{fileName}'; a.click();
                URL.revokeObjectURL(url);
            }})()");
    }

    // ════ HELPERS ════

    private decimal GetPercentage(int count)
    {
        if (latestReport is null || latestReport.TotalPayments == 0) return 0;
        return Math.Round(100m * count / latestReport.TotalPayments, 1);
    }

    internal static Color GetMatchStatusColor(ReconciliationMatchStatus status) => status switch
    {
        ReconciliationMatchStatus.Matched => Color.Success,
        ReconciliationMatchStatus.AmountMismatch => Color.Warning,
        ReconciliationMatchStatus.UnmatchedInRazorpay => Color.Error,
        ReconciliationMatchStatus.MissingInRazorpay => Color.Dark,
        _ => Color.Default
    };

    internal static string GetMatchStatusIcon(ReconciliationMatchStatus status) => status switch
    {
        ReconciliationMatchStatus.Matched => Icons.Material.Filled.CheckCircle,
        ReconciliationMatchStatus.AmountMismatch => Icons.Material.Filled.Warning,
        ReconciliationMatchStatus.UnmatchedInRazorpay => Icons.Material.Filled.ErrorOutline,
        ReconciliationMatchStatus.MissingInRazorpay => Icons.Material.Filled.HelpOutline,
        _ => Icons.Material.Filled.Info
    };

    internal static string GetMatchStatusLabel(ReconciliationMatchStatus status) => status switch
    {
        ReconciliationMatchStatus.Matched => "Matched",
        ReconciliationMatchStatus.AmountMismatch => "Mismatch",
        ReconciliationMatchStatus.UnmatchedInRazorpay => "Unmatched",
        ReconciliationMatchStatus.MissingInRazorpay => "Missing",
        _ => status.ToString()
    };

    internal static Color GetReportStatusColor(ReconciliationReportStatus status) => status switch
    {
        ReconciliationReportStatus.Completed => Color.Success,
        ReconciliationReportStatus.InProgress => Color.Info,
        ReconciliationReportStatus.Pending => Color.Default,
        ReconciliationReportStatus.Failed => Color.Error,
        _ => Color.Default
    };

    internal static string GetReportStatusIcon(ReconciliationReportStatus status) => status switch
    {
        ReconciliationReportStatus.Completed => Icons.Material.Filled.CheckCircle,
        ReconciliationReportStatus.InProgress => Icons.Material.Filled.HourglassBottom,
        ReconciliationReportStatus.Pending => Icons.Material.Filled.Schedule,
        ReconciliationReportStatus.Failed => Icons.Material.Filled.Error,
        _ => Icons.Material.Filled.Info
    };

    internal static Color GetMatchRateColor(decimal rate) => rate switch
    {
        >= 98m => Color.Success,
        >= 90m => Color.Warning,
        _ => Color.Error
    };

    internal static string FormatCurrency(decimal? amount) =>
        amount is null ? "—" : $"₹{amount.Value:N2}";

    private bool IsItemResolved(ReconciliationItemDto item) =>
        item.Resolution is not null and not ReconciliationResolution.Pending;
}

// ════ DIALOG RESULT TYPES ════

public sealed class RunReconciliationDialogResult
{
    public DateOnly PeriodStart { get; init; }
    public DateOnly PeriodEnd { get; init; }
}

public sealed class UploadSettlementDialogResult
{
    public IBrowserFile File { get; init; } = null!;
    public DateOnly SettlementDate { get; init; }
}
