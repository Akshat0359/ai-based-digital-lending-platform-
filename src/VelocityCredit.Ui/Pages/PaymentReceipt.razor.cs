using Microsoft.AspNetCore.Components;
using VelocityCredit.ApiClient.Services;
using VelocityCredit.Contracts.Payments;
using VelocityCredit.Domain.Enums;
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
    private RefundDto[] refunds = [];
    private bool isLoading = true;
    private string? errorMessage;

    /// <summary>Total of refunds whose status is final-success. Phase 03 §22.5.</summary>
    private decimal RefundedTotal => refunds
        .Where(r => r.Status == Domain.Enums.RefundStatus.Processed)
        .Sum(r => r.Amount);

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
            var refundsTask = PaymentsApiClient.GetPaymentRefundsAsync(PaymentId);

            await Task.WhenAll(receiptTask, paymentTask, refundsTask);

            var receiptResponse = receiptTask.Result;
            var paymentResponse = paymentTask.Result;
            var refundsResponse = refundsTask.Result;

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

            // Refund history is best-effort: a failure here should not block
            // the receipt from rendering. Phase 03 §22.5.
            if (refundsResponse.Success && refundsResponse.Data is { } list)
            {
                refunds = [.. list.OrderByDescending(r => r.InitiatedAt)];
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

    /// <summary>
    /// Maps a <see cref="RefundStatus"/> to a MudBlazor colour for visual consistency
    /// with the rest of the receipt page. Phase 03 §22.5.
    /// </summary>
    internal static MudBlazor.Color GetRefundColor(RefundStatus status) => status switch
    {
        RefundStatus.Processed => MudBlazor.Color.Success,
        RefundStatus.Pending => MudBlazor.Color.Warning,
        RefundStatus.Initiated => MudBlazor.Color.Info,
        RefundStatus.Failed => MudBlazor.Color.Error,
        _ => MudBlazor.Color.Default
    };

    /// <summary>Maps a <see cref="RefundStatus"/> to a Material icon. Phase 03 §22.5.</summary>
    internal static string GetRefundIcon(RefundStatus status) => status switch
    {
        RefundStatus.Processed => MudBlazor.Icons.Material.Filled.CheckCircle,
        RefundStatus.Pending => MudBlazor.Icons.Material.Filled.HourglassBottom,
        RefundStatus.Initiated => MudBlazor.Icons.Material.Filled.Replay,
        RefundStatus.Failed => MudBlazor.Icons.Material.Filled.ErrorOutline,
        _ => MudBlazor.Icons.Material.Filled.Help
    };
}
