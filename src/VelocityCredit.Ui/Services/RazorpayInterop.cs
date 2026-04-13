using Microsoft.JSInterop;

namespace VelocityCredit.Ui.Services;

/// <summary>
/// Options for initializing Razorpay Checkout.
/// </summary>
public sealed class RazorpayCheckoutOptions
{
    public string KeyId { get; init; } = string.Empty;
    public long AmountInPaise { get; init; }
    public string Currency { get; init; } = "INR";
    public string OrderId { get; init; } = string.Empty;
    public string? Description { get; init; }
    public string? BorrowerName { get; init; }
    public string? BorrowerEmail { get; init; }
    public string? BorrowerPhone { get; init; }
}

/// <summary>
/// Result from Razorpay Checkout callback.
/// </summary>
public sealed class RazorpayCallbackResult
{
    public bool Success { get; init; }
    public bool Cancelled { get; init; }
    public string? RazorpayPaymentId { get; init; }
    public string? RazorpayOrderId { get; init; }
    public string? RazorpaySignature { get; init; }
    public string? Error { get; init; }
}

/// <summary>
/// JavaScript interop service for Razorpay Checkout integration.
/// </summary>
public interface IRazorpayInterop
{
    Task<RazorpayCallbackResult> OpenCheckoutAsync(RazorpayCheckoutOptions options);
    Task PrintReceiptAsync();
}

/// <summary>
/// Default implementation using IJSRuntime.
/// </summary>
public sealed class RazorpayInterop : IRazorpayInterop
{
    private readonly IJSRuntime _js;

    public RazorpayInterop(IJSRuntime js) => _js = js;

    public async Task<RazorpayCallbackResult> OpenCheckoutAsync(RazorpayCheckoutOptions options)
    {
        try
        {
            return await _js.InvokeAsync<RazorpayCallbackResult>("razorpayInterop.openCheckout", options);
        }
        catch (JSException)
        {
            return new RazorpayCallbackResult
            {
                Success = false,
                Cancelled = false,
                Error = "Payment gateway unavailable. Please try again later."
            };
        }
    }

    public async Task PrintReceiptAsync()
    {
        await _js.InvokeVoidAsync("razorpayInterop.printReceipt");
    }
}
