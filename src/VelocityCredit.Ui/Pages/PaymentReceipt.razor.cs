using Microsoft.AspNetCore.Components;
using VelocityCredit.ApiClient.Services;
using VelocityCredit.Contracts.Payments;
using VelocityCredit.Ui.Services;

namespace VelocityCredit.Ui.Pages;

/// <summary>
/// Print-friendly payment receipt page.
/// Displays a structured receipt with payment details suitable for printing.
/// Route: /payments/{PaymentId}/receipt
/// </summary>
public partial class PaymentReceipt : ComponentBase
{
    private PaymentReceiptDto? receipt;
    private PaymentDetailDto? payment;
    private bool isLoading = true;
    private string? errorMessage;

    /// <summary>Gets or sets the payment ID from the route parameter.</summary>
    [Parameter]
    public Guid PaymentId { get; set; }

    /// <summary>Gets or sets the payments API client.</summary>
    [Inject]
    public IPaymentsApiClient PaymentsApiClient { get; set; } = default!;

    /// <summary>Gets or sets the Razorpay JS interop service for printing.</summary>
    [Inject]
    public IRazorpayInterop RazorpayInterop { get; set; } = default!;

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        await LoadReceiptAsync();
    }

    private async Task LoadReceiptAsync()
    {
        isLoading = true;
        errorMessage = null;

        try
        {
            var receiptTask = PaymentsApiClient.GetPaymentReceiptAsync(PaymentId);
            var paymentTask = PaymentsApiClient.GetPaymentAsync(PaymentId);

            await Task.WhenAll(receiptTask, paymentTask);

            var receiptResponse = receiptTask.Result;
            var paymentResponse = paymentTask.Result;

            if (receiptResponse.Success && receiptResponse.Data is not null)
            {
                receipt = receiptResponse.Data;
            }
            else
            {
                errorMessage = receiptResponse.Message ?? "Failed to load receipt data.";
                return;
            }

            if (paymentResponse.Success && paymentResponse.Data is not null)
            {
                payment = paymentResponse.Data;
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

    private async Task PrintReceiptAsync()
    {
        await RazorpayInterop.PrintReceiptAsync();
    }
}
