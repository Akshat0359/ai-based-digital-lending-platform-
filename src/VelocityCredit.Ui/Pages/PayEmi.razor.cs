using Microsoft.AspNetCore.Components;
using MudBlazor;
using VelocityCredit.ApiClient.Services;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Contracts.Payments;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Ui.Services;

namespace VelocityCredit.Ui.Pages;

/// <summary>
/// Payment page for a single EMI installment.
/// Opens Razorpay checkout and handles success, cancellation, and failure flows.
/// Route: /my-loans/{LoanId}/pay/{EmiId}
/// </summary>
public partial class PayEmi : ComponentBase, IDisposable
{
    private EmiDto? emi;
    private string loanNumber = string.Empty;
    private bool isLoading = true;
    private bool isProcessing;
    private bool wasCancelled;
    private string? errorMessage;
    private List<BreadcrumbItem> breadcrumbs = [];
    private readonly CancellationTokenSource _disposalCts = new();

    /// <summary>Gets or sets the loan ID from the route parameter.</summary>
    [Parameter]
    public Guid LoanId { get; set; }

    /// <summary>Gets or sets the EMI ID from the route parameter.</summary>
    [Parameter]
    public Guid EmiId { get; set; }

    /// <summary>Gets or sets the loans API client.</summary>
    [Inject]
    public ILoansApiClient LoansApiClient { get; set; } = default!;

    /// <summary>Gets or sets the payments API client.</summary>
    [Inject]
    public IPaymentsApiClient PaymentsApiClient { get; set; } = default!;

    /// <summary>Gets or sets the Razorpay JS interop service.</summary>
    [Inject]
    public IRazorpayInterop RazorpayInterop { get; set; } = default!;

    /// <summary>Gets or sets the navigation manager.</summary>
    [Inject]
    public NavigationManager Navigation { get; set; } = default!;

    /// <summary>Calculates the total payable amount including late fees.</summary>
    private decimal TotalPayable => emi is not null
        ? emi.TotalAmount + emi.LateFee
        : 0;

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        breadcrumbs =
        [
            new BreadcrumbItem("My Loans", href: "/my-loans"),
            new BreadcrumbItem("Loan Detail", href: $"/my-loans/{LoanId}"),
            new BreadcrumbItem("Pay EMI", href: null, disabled: true)
        ];

        await LoadEmiAsync();
    }

    private async Task LoadEmiAsync()
    {
        isLoading = true;
        errorMessage = null;

        try
        {
            var response = await LoansApiClient.GetLoanAsync(LoanId);

            if (response.Success && response.Data is not null)
            {
                loanNumber = response.Data.LoanNumber;
                emi = response.Data.Emis.FirstOrDefault(e => e.Id == EmiId);

                if (emi is null)
                {
                    errorMessage = "EMI installment not found for this loan.";
                }
            }
            else
            {
                errorMessage = response.Message ?? "Failed to load loan details.";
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

    private async Task HandlePayAsync()
    {
        if (emi is null || isProcessing)
        {
            return;
        }

        isProcessing = true;
        wasCancelled = false;

        try
        {
            // Step 1 – Create a Razorpay order on the server
            var orderResponse = await PaymentsApiClient.CreatePaymentOrderAsync(
                LoanId, EmiId, TotalPayable);

            if (!orderResponse.Success || orderResponse.Data is null)
            {
                errorMessage = orderResponse.Message ?? "Failed to create payment order.";
                return;
            }

            var order = orderResponse.Data;

            // Step 2 – Open Razorpay Checkout via JS interop
            var checkoutResult = await RazorpayInterop.OpenCheckoutAsync(new RazorpayCheckoutOptions
            {
                KeyId = order.KeyId,
                AmountInPaise = (long)Math.Round(order.Amount * 100m, MidpointRounding.AwayFromZero),
                Currency = order.Currency,
                OrderId = order.RazorpayOrderId,
                Description = $"EMI #{emi.InstallmentNumber} – {loanNumber}"
            });

            if (checkoutResult.Cancelled)
            {
                // Step 3a – User closed the checkout modal
                wasCancelled = true;
                return;
            }

            if (!checkoutResult.Success
                || string.IsNullOrEmpty(checkoutResult.RazorpayPaymentId)
                || string.IsNullOrEmpty(checkoutResult.RazorpaySignature))
            {
                // Step 3b – Checkout failed
                Navigation.NavigateTo($"/payments/failed/{order.PaymentId}");
                return;
            }

            // Step 4 – Verify payment signature on the server
            var verifyResponse = await PaymentsApiClient.VerifyPaymentAsync(
                checkoutResult.RazorpayOrderId!,
                checkoutResult.RazorpayPaymentId,
                checkoutResult.RazorpaySignature);

            if (verifyResponse.Success && verifyResponse.Data is { IsValid: true })
            {
                Navigation.NavigateTo($"/payments/success/{verifyResponse.Data.PaymentId}");
                return;
            }

            // Step 4-rescue – If synchronous /verify failed (e.g. modal abandoned
            // mid-flight, transient signature mismatch, or 5xx) the webhook may
            // still capture the payment within seconds. Poll the payment row
            // every 2 s for up to 30 s before giving up. Phase 03 §22.1.
            var rescued = await PollForCapturedPaymentAsync(order.PaymentId, ct: _disposalCts.Token);

            if (rescued is { Status: PaymentStatus.Captured })
            {
                Navigation.NavigateTo($"/payments/success/{rescued.Id}");
            }
            else
            {
                Navigation.NavigateTo($"/payments/failed/{order.PaymentId}");
            }
        }
        catch (Exception ex)
        {
            errorMessage = $"Payment failed: {ex.Message}";
        }
        finally
        {
            isProcessing = false;
        }
    }

    /// <summary>
    /// Polls <c>GET /payments/{id}</c> every <paramref name="delayMs"/> ms for up
    /// to <paramref name="maxAttempts"/> attempts, returning the payment row as
    /// soon as it reaches a terminal state (<see cref="PaymentStatus.Captured"/>
    /// or <see cref="PaymentStatus.Failed"/>) or <see langword="null"/> when the
    /// budget is exhausted or the supplied <paramref name="ct"/> is signalled
    /// (e.g. the component disposes / the user navigates away). Visible-for-testing.
    /// </summary>
    internal async Task<PaymentDetailDto?> PollForCapturedPaymentAsync(
        Guid paymentId,
        int maxAttempts = 15,
        int delayMs = 2000,
        CancellationToken ct = default)
    {
        for (var attempt = 0; attempt < maxAttempts; attempt++)
        {
            if (ct.IsCancellationRequested)
            {
                return null;
            }

            try
            {
                var response = await PaymentsApiClient.GetPaymentAsync(paymentId, ct);
                if (response.Success && response.Data is { } payment)
                {
                    if (payment.Status is PaymentStatus.Captured or PaymentStatus.Failed)
                    {
                        return payment;
                    }
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return null;
            }
            catch
            {
                // swallow transient errors and keep polling
            }

            if (attempt < maxAttempts - 1)
            {
                try
                {
                    await Task.Delay(delayMs, ct);
                }
                catch (OperationCanceledException)
                {
                    return null;
                }
            }
        }

        return null;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (!_disposalCts.IsCancellationRequested)
        {
            _disposalCts.Cancel();
        }
        _disposalCts.Dispose();
    }

    private static Color GetEmiStatusColor(EmiStatus status) => status switch
    {
        EmiStatus.Upcoming => Color.Info,
        EmiStatus.Due => Color.Warning,
        EmiStatus.Overdue => Color.Error,
        EmiStatus.Paid => Color.Success,
        EmiStatus.PartiallyPaid => Color.Warning,
        EmiStatus.Waived => Color.Default,
        _ => Color.Default
    };
}
