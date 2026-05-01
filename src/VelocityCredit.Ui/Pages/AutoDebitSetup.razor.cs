using Microsoft.AspNetCore.Components;
using MudBlazor;
using VelocityCredit.ApiClient.Services;
using VelocityCredit.Contracts.Payments;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Ui.Services;

namespace VelocityCredit.Ui.Pages;

/// <summary>
/// Auto-debit mandate setup and management page.
/// Allows users to set up, view, or cancel automatic EMI payments.
/// Route: /my-loans/{LoanId}/auto-debit
/// </summary>
public partial class AutoDebitSetup : ComponentBase, IDisposable
{
    /// <summary>
    /// Constant version string for the e-mandate consent text. Phase 03 §22.2.
    /// Bump when the legal text changes; the previous version stays as a row
    /// in the audit trail so historical mandates remain attributable.
    /// </summary>
    public const string ConsentVersion = "v1";

    /// <summary>How often to poll while the mandate is pending activation.</summary>
    internal const int PollingIntervalMs = 5000;

    /// <summary>Wait before showing the "Resume setup" button. Phase 03 §22.2 / §26.</summary>
    internal const int ResumeButtonGraceMs = 60_000;

    private AutoDebitMandateDto? mandate;
    private bool isLoading = true;
    private bool isProcessing;
    private string? errorMessage;
    private bool consentAccepted;
    private bool isPollingForActivation;
    private bool showResumeButton;
    private CancellationTokenSource? pollingCts;

    private readonly List<BreadcrumbItem> breadcrumbs = [];

    /// <summary>Gets or sets the loan ID from the route parameter.</summary>
    [Parameter]
    public Guid LoanId { get; set; }

    /// <summary>Gets or sets the payments API client.</summary>
    [Inject]
    public IPaymentsApiClient PaymentsApiClient { get; set; } = default!;

    /// <summary>Gets or sets the navigation manager.</summary>
    [Inject]
    public NavigationManager Navigation { get; set; } = default!;

    /// <summary>Gets or sets the MudBlazor dialog service.</summary>
    [Inject]
    public IDialogService DialogService { get; set; } = default!;

    /// <summary>Gets or sets the Razorpay JS interop service.</summary>
    [Inject]
    public IRazorpayInterop RazorpayInterop { get; set; } = default!;

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        InitializeBreadcrumbs();
        await LoadMandateStatusAsync();
    }

    private void InitializeBreadcrumbs()
    {
        breadcrumbs.Add(new BreadcrumbItem("My Loans", "/my-loans"));
        breadcrumbs.Add(new BreadcrumbItem("Loan Detail", $"/my-loans/{LoanId}"));
        breadcrumbs.Add(new BreadcrumbItem("Auto-Debit", null, disabled: true));
    }

    private async Task LoadMandateStatusAsync()
    {
        isLoading = true;
        errorMessage = null;

        try
        {
            var response = await PaymentsApiClient.GetAutoDebitStatusAsync(LoanId);

            if (response.Success)
            {
                mandate = response.Data;

                // If we landed back on the page after the borrower completed
                // the hosted flow, the mandate may already be Active — in
                // that case there is nothing more to do.
                if (mandate is { Status: MandateStatus.Active })
                {
                    Navigation.NavigateTo($"/my-loans/{LoanId}/auto-debit/status");
                    return;
                }

                if (mandate is { Status: MandateStatus.Created or MandateStatus.Authenticated })
                {
                    StartPollingForActivation();
                }
            }
            else
            {
                errorMessage = response.Message ?? "Failed to load mandate status.";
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

    private async Task SetupMandateAsync()
    {
        if (!consentAccepted)
        {
            errorMessage = "Please accept the e-mandate authorisation terms to continue.";
            return;
        }

        isProcessing = true;
        errorMessage = null;

        try
        {
            var response = await PaymentsApiClient.SetupAutoDebitAsync(LoanId);

            if (response.Success && response.Data is { } setup
                && !string.IsNullOrWhiteSpace(setup.AuthorizationUrl))
            {
                // Open Razorpay's hosted authorisation page in a new tab so
                // the borrower's session in this app is preserved.
                await RazorpayInterop.OpenHostedUrlInNewTabAsync(setup.AuthorizationUrl);
                await LoadMandateStatusAsync();
                StartPollingForActivation();
            }
            else
            {
                errorMessage = response.Message ?? "Failed to initiate mandate setup.";
            }
        }
        catch (Exception ex)
        {
            errorMessage = $"An error occurred: {ex.Message}";
        }
        finally
        {
            isProcessing = false;
        }
    }

    /// <summary>
    /// Resumes an in-flight mandate setup by re-fetching the same Razorpay
    /// hosted URL and re-opening it in a new tab. Phase 03 §22.2 (B2).
    /// </summary>
    private async Task ResumeSetupAsync()
    {
        isProcessing = true;
        errorMessage = null;

        try
        {
            var response = await PaymentsApiClient.ResumeAutoDebitSetupAsync(LoanId);

            if (response.Success && response.Data is { } setup
                && !string.IsNullOrWhiteSpace(setup.AuthorizationUrl))
            {
                await RazorpayInterop.OpenHostedUrlInNewTabAsync(setup.AuthorizationUrl);
                showResumeButton = false;
                StartPollingForActivation();
            }
            else
            {
                errorMessage = response.Message ?? "Failed to resume mandate setup.";
            }
        }
        catch (Exception ex)
        {
            errorMessage = $"An error occurred: {ex.Message}";
        }
        finally
        {
            isProcessing = false;
        }
    }

    private void StartPollingForActivation()
    {
        if (isPollingForActivation) return;

        StopPolling();
        pollingCts = new CancellationTokenSource();
        isPollingForActivation = true;
        showResumeButton = false;
        _ = PollLoopAsync(pollingCts.Token);
        _ = ScheduleResumeButtonAsync(pollingCts.Token);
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
                var response = await PaymentsApiClient.GetAutoDebitStatusAsync(LoanId);
                if (ct.IsCancellationRequested) return;

                if (response.Success && response.Data is { } current)
                {
                    mandate = current;

                    if (current.Status == MandateStatus.Active)
                    {
                        await InvokeAsync(() =>
                        {
                            isPollingForActivation = false;
                            Navigation.NavigateTo($"/my-loans/{LoanId}/auto-debit/status");
                        });
                        return;
                    }

                    if (current.Status is MandateStatus.Cancelled
                        or MandateStatus.Expired
                        or MandateStatus.Paused)
                    {
                        await InvokeAsync(() =>
                        {
                            isPollingForActivation = false;
                            StateHasChanged();
                        });
                        return;
                    }

                    await InvokeAsync(StateHasChanged);
                }
            }
            catch
            {
                // Swallow transient errors and keep polling — webhook may still land.
            }
        }
    }

    private async Task ScheduleResumeButtonAsync(CancellationToken ct)
    {
        try
        {
            await Task.Delay(ResumeButtonGraceMs, ct);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (ct.IsCancellationRequested) return;

        if (mandate is { Status: MandateStatus.Created or MandateStatus.Authenticated })
        {
            await InvokeAsync(() =>
            {
                showResumeButton = true;
                StateHasChanged();
            });
        }
    }

    private void StopPolling()
    {
        pollingCts?.Cancel();
        pollingCts?.Dispose();
        pollingCts = null;
        isPollingForActivation = false;
    }

    private async Task ConfirmCancelMandateAsync()
    {
        var result = await DialogService.ShowMessageBox(
            "Cancel Auto-Debit",
            "Are you sure you want to cancel your auto-debit mandate? " +
            "You will need to make future EMI payments manually.",
            yesText: "Yes, Cancel",
            cancelText: "Keep Active");

        if (result == true)
        {
            await CancelMandateAsync();
        }
    }

    private async Task CancelMandateAsync()
    {
        if (mandate is null)
        {
            return;
        }

        isProcessing = true;

        try
        {
            var response = await PaymentsApiClient.CancelAutoDebitAsync(mandate.Id);

            if (response.Success)
            {
                StopPolling();
                await LoadMandateStatusAsync();
            }
            else
            {
                errorMessage = response.Message ?? "Failed to cancel mandate.";
            }
        }
        catch (Exception ex)
        {
            errorMessage = $"An error occurred: {ex.Message}";
        }
        finally
        {
            isProcessing = false;
        }
    }

    /// <inheritdoc/>
    public void Dispose() => StopPolling();
}
