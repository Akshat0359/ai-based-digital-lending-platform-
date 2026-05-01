using Microsoft.AspNetCore.Components;
using MudBlazor;
using VelocityCredit.ApiClient.Services;
using VelocityCredit.Contracts.Payments;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Ui.Pages;

/// <summary>
/// Timeline-based disbursement tracking page.
/// Shows the progress of loan disbursement with bank details.
/// Route: /my-loans/{LoanId}/disbursement
/// </summary>
public partial class DisbursementStatusPage : ComponentBase, IDisposable
{
    /// <summary>How often to refresh while the transfer is in flight. Phase 03 §22.4.</summary>
    internal const int PollingIntervalMs = 5000;

    protected DisbursementTransferDto? disbursement;
    protected bool isLoading = true;
    protected string? errorMessage;
    private CancellationTokenSource? pollingCts;

    protected readonly List<BreadcrumbItem> breadcrumbs = [];

    /// <summary>Gets or sets the loan ID from the route parameter.</summary>
    [Parameter]
    public Guid LoanId { get; set; }

    /// <summary>Gets or sets the payments API client.</summary>
    [Inject]
    public IPaymentsApiClient PaymentsApiClient { get; set; } = default!;

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        InitializeBreadcrumbs();
        await LoadDisbursementAsync();
    }

    private void InitializeBreadcrumbs()
    {
        breadcrumbs.Add(new BreadcrumbItem("My Loans", "/my-loans"));
        breadcrumbs.Add(new BreadcrumbItem("Loan Detail", $"/my-loans/{LoanId}"));
        breadcrumbs.Add(new BreadcrumbItem("Disbursement", null, disabled: true));
    }

    private async Task LoadDisbursementAsync()
    {
        isLoading = true;
        errorMessage = null;

        try
        {
            var response = await PaymentsApiClient.GetDisbursementStatusAsync(LoanId);

            if (response.Success && response.Data is not null)
            {
                disbursement = response.Data;

                // Poll while the transfer is in flight; webhook-driven updates
                // typically land within seconds in Live mode. Phase 03 §22.4.
                if (disbursement.Status is Domain.Enums.DisbursementStatus.Initiated
                    or Domain.Enums.DisbursementStatus.Processing)
                {
                    StartPolling();
                }
            }
            else
            {
                errorMessage = response.Message ?? "Failed to load disbursement details.";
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

    private void StartPolling()
    {
        StopPolling();
        pollingCts = new CancellationTokenSource();
        _ = PollLoopAsync(pollingCts.Token);
    }

    private async Task PollLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(PollingIntervalMs, ct);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            if (ct.IsCancellationRequested) return;

            try
            {
                var response = await PaymentsApiClient.GetDisbursementStatusAsync(LoanId);
                if (ct.IsCancellationRequested) return;

                if (response.Success && response.Data is { } current)
                {
                    disbursement = current;
                    await InvokeAsync(StateHasChanged);

                    // Stop polling once the transfer reaches a terminal state.
                    if (current.Status is not Domain.Enums.DisbursementStatus.Initiated
                            and not Domain.Enums.DisbursementStatus.Processing)
                    {
                        StopPolling();
                        return;
                    }
                }
            }
            catch
            {
                // Swallow transient errors and keep polling.
            }
        }
    }

    private void StopPolling()
    {
        pollingCts?.Cancel();
        pollingCts?.Dispose();
        pollingCts = null;
    }

    /// <inheritdoc/>
    public void Dispose() => StopPolling();

    protected Color GetStepColor(Domain.Enums.DisbursementStatus step)
    {
        if (disbursement is null)
        {
            return Color.Default;
        }

        if (disbursement.Status is Domain.Enums.DisbursementStatus.Failed or
            Domain.Enums.DisbursementStatus.Reversed)
        {
            return (int)disbursement.Status >= (int)step ? Color.Error : Color.Default;
        }

        return (int)disbursement.Status >= (int)step ? Color.Success : Color.Default;
    }

    protected string GetStepIcon(Domain.Enums.DisbursementStatus step)
    {
        if (disbursement is null)
        {
            return Icons.Material.Filled.RadioButtonUnchecked;
        }

        if (disbursement.Status == Domain.Enums.DisbursementStatus.Failed &&
            (int)step >= (int)disbursement.Status)
        {
            return Icons.Material.Filled.Error;
        }

        if (disbursement.Status == Domain.Enums.DisbursementStatus.Reversed &&
            step == Domain.Enums.DisbursementStatus.Completed)
        {
            return Icons.Material.Filled.Undo;
        }

        if ((int)disbursement.Status > (int)step)
        {
            return Icons.Material.Filled.CheckCircle;
        }

        if ((int)disbursement.Status == (int)step)
        {
            return disbursement.Status == Domain.Enums.DisbursementStatus.Completed
                ? Icons.Material.Filled.CheckCircle
                : Icons.Material.Filled.HourglassBottom;
        }

        return Icons.Material.Filled.RadioButtonUnchecked;
    }

    protected string GetProcessingDescription()
    {
        if (disbursement is null)
        {
            return string.Empty;
        }

        return disbursement.Status switch
        {
            Domain.Enums.DisbursementStatus.Processing => "Transfer is being processed by the bank",
            Domain.Enums.DisbursementStatus.Completed => "Transfer processed successfully",
            Domain.Enums.DisbursementStatus.Failed => "Transfer processing failed",
            Domain.Enums.DisbursementStatus.Reversed => "Transfer was reversed",
            _ => "Waiting for transfer to be submitted"
        };
    }
}
