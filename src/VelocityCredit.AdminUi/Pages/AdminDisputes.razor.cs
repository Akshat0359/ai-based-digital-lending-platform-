using Microsoft.AspNetCore.Components;
using MudBlazor;
using VelocityCredit.AdminApiClient.Services;
using VelocityCredit.Contracts.Payments;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.AdminUi.Pages;

/// <summary>Admin disputes screen — Phase 03 §23.3.</summary>
public partial class AdminDisputes : ComponentBase, IDisposable
{
    private List<DisputeDto> disputes = new();
    private bool isLoading;
    private string? errorMessage;
    private DisputeStatus? statusFilter;
    private System.Threading.CancellationTokenSource? _cts;

    [Inject] public IAdminDisputesApiClient DisputesClient { get; set; } = default!;
    [Inject] public ISnackbar Snackbar { get; set; } = default!;
    [Inject] public IDialogService Dialog { get; set; } = default!;

    protected override async Task OnInitializedAsync() => await LoadAsync();

    private async Task LoadAsync()
    {
        _cts?.Cancel();
        _cts = new System.Threading.CancellationTokenSource();
        isLoading = true;
        errorMessage = null;
        try
        {
            var resp = await DisputesClient.ListAsync(
                status: statusFilter, pageNumber: 1, pageSize: 100, cancellationToken: _cts.Token);
            if (resp.Success && resp.Data is not null)
                disputes = resp.Data.Items?.ToList() ?? new();
            else
                errorMessage = resp.Message ?? "Failed to load disputes.";
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { errorMessage = $"Failed to load disputes: {ex.Message}"; }
        finally { isLoading = false; StateHasChanged(); }
    }

    private Task ReloadAsync() => LoadAsync();

    private async Task OnStatusChanged(DisputeStatus? value)
    {
        statusFilter = value;
        await LoadAsync();
    }

    private async Task SubmitEvidenceAsync(Guid disputeId)
    {
        var input = await Dialog.ShowMessageBox(
            new MessageBoxOptions
            {
                Title = "Submit Evidence",
                Message = "Use the document upload screen to attach evidence first, " +
                          "then enter the document id here.",
                YesText = "Open document upload",
                CancelText = "Cancel",
            });
        if (input != true) return;
        // Real screen would inline a document picker; for the minimal viable
        // implementation we surface a snackbar prompting the operator to use the
        // existing document workflow via the loan/borrower drawer.
        Snackbar.Add(
            "Upload evidence via the loan documents screen, then re-open this dispute to attach.",
            Severity.Info);
    }

    private async Task EscalateAsync(Guid disputeId)
    {
        var note = "Escalated from disputes screen.";
        try
        {
            var r = await DisputesClient.EscalateAsync(disputeId, note);
            if (r.Success) { Snackbar.Add("Dispute escalated.", Severity.Success); await LoadAsync(); }
            else Snackbar.Add(r.Message ?? "Escalate failed.", Severity.Error);
        }
        catch (Exception ex) { Snackbar.Add($"Escalate failed: {ex.Message}", Severity.Error); }
    }

    private static bool CanSubmit(DisputeStatus s) => s is DisputeStatus.Open or DisputeStatus.UnderReview;
    private static bool CanEscalate(DisputeStatus s) => s is DisputeStatus.Open or DisputeStatus.UnderReview;

    private static Color StatusColor(DisputeStatus s) => s switch
    {
        DisputeStatus.Open => Color.Warning,
        DisputeStatus.UnderReview => Color.Info,
        DisputeStatus.Won => Color.Success,
        DisputeStatus.Lost => Color.Error,
        DisputeStatus.Closed => Color.Default,
        _ => Color.Default,
    };

    public void Dispose() { _cts?.Cancel(); _cts?.Dispose(); }
}
