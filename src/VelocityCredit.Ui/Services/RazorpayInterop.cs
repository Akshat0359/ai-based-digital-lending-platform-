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

    /// <summary>
    /// Opens a Razorpay hosted URL (e.g. an e-mandate authorization page) in a
    /// new browser tab. Returns <c>true</c> when the popup opened successfully;
    /// when popups are blocked, when the URL is null/empty/whitespace, or when
    /// the URL fails the JS-side host allow-list check, the helper returns
    /// <see langword="false"/> (and falls back to a same-tab navigation only
    /// when the URL was an allowed Razorpay host). Phase 03 §22.6.
    /// </summary>
    Task<bool> OpenHostedUrlInNewTabAsync(string? url);

    /// <summary>
    /// Stashes a return-to URL in <c>localStorage</c> so the page rendered after
    /// the borrower returns from a Razorpay hosted flow can resume cleanly.
    /// Pass <see langword="null"/> to clear. Phase 03 §22.6.
    /// </summary>
    Task PrefersReturnToAsync(string? url);

    /// <summary>
    /// Reads (and atomically clears) the return-to URL previously stashed via
    /// <see cref="PrefersReturnToAsync"/>. Returns <see langword="null"/> when
    /// no value is set, when <c>localStorage</c> is unavailable (private
    /// browsing), or when the JS interop call fails. Phase 03 §22.6.
    /// </summary>
    Task<string?> ReadReturnToAsync();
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

    public async Task<bool> OpenHostedUrlInNewTabAsync(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return false;
        }

        try
        {
            return await _js.InvokeAsync<bool>("razorpayInterop.openHostedUrlInNewTab", url);
        }
        catch (JSException)
        {
            return false;
        }
    }

    public async Task PrefersReturnToAsync(string? url)
    {
        try
        {
            await _js.InvokeVoidAsync("razorpayInterop.prefersReturnTo", url);
        }
        catch (JSException)
        {
            // localStorage may be disabled (private browsing); silently ignore.
        }
    }

    public async Task<string?> ReadReturnToAsync()
    {
        try
        {
            return await _js.InvokeAsync<string?>("razorpayInterop.readReturnTo");
        }
        catch (JSException)
        {
            return null;
        }
    }
}
