using Microsoft.AspNetCore.Components;
using MudBlazor;
using VelocityCredit.AdminApiClient.Services;
using VelocityCredit.Contracts.Payments;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.AdminUi.Pages;

/// <summary>Admin merchant funding ledger screen — Phase 03 §23.4.</summary>
public partial class AdminFundingLedger : ComponentBase, IDisposable
{
    private List<FundingLedgerEntryDto> entries = new();
    private FundingBalanceSnapshotDto? balance;
    private bool isLoading;
    private string? errorMessage;
    private System.Threading.CancellationTokenSource? _cts;

    [Inject] public IAdminFundingApiClient FundingClient { get; set; } = default!;
    [Inject] public IDialogService Dialog { get; set; } = default!;
    [Inject] public ISnackbar Snackbar { get; set; } = default!;

    protected override async Task OnInitializedAsync() => await LoadAsync();

    private async Task LoadAsync()
    {
        _cts?.Cancel();
        _cts = new System.Threading.CancellationTokenSource();
        isLoading = true;
        errorMessage = null;
        try
        {
            var listTask = FundingClient.ListAsync(
                pageNumber: 1, pageSize: 100, cancellationToken: _cts.Token);
            var balTask = FundingClient.GetBalanceAsync(_cts.Token);
            await Task.WhenAll(listTask, balTask);
            var listResp = await listTask;
            var balResp = await balTask;

            if (listResp.Success && listResp.Data is not null)
                entries = listResp.Data.Items?.ToList() ?? new();
            else
                errorMessage = listResp.Message ?? "Failed to load ledger.";

            if (balResp.Success && balResp.Data is not null)
                balance = balResp.Data;
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { errorMessage = $"Failed to load ledger: {ex.Message}"; }
        finally { isLoading = false; StateHasChanged(); }
    }

    private Task ReloadAsync() => LoadAsync();

    private async Task OpenTopUpDialog()
    {
        var parameters = new DialogParameters();
        var dialog = await Dialog.ShowAsync<RecordTopUpDialog>("Record Top-up", parameters,
            new DialogOptions { CloseButton = true, MaxWidth = MaxWidth.Small, FullWidth = true });
        var result = await dialog.Result;
        if (result is not null && !result.Canceled && result.Data is RecordFundingTopUpRequest req)
        {
            try
            {
                var r = await FundingClient.RecordTopUpAsync(req);
                if (r.Success)
                {
                    Snackbar.Add("Top-up recorded.", Severity.Success);
                    await LoadAsync();
                }
                else Snackbar.Add(r.Message ?? "Failed to record top-up.", Severity.Error);
            }
            catch (Exception ex) { Snackbar.Add($"Failed: {ex.Message}", Severity.Error); }
        }
    }

    private static Color DirectionColor(FundingDirection d) => d switch
    {
        FundingDirection.TopUp => Color.Success,
        FundingDirection.Disbursement => Color.Primary,
        FundingDirection.Adjustment => Color.Info,
        _ => Color.Default,
    };

    public void Dispose() { _cts?.Cancel(); _cts?.Dispose(); }
}
