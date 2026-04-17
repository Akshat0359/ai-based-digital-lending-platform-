using VelocityCredit.Application.Abstractions.Models;

namespace VelocityCredit.Application.Abstractions;

/// <summary>
/// Abstracts Razorpay payment gateway operations.
/// </summary>
public interface IRazorpayService
{
    /// <summary>
    /// The Razorpay public <c>key_id</c>, surfaced to the client so the browser
    /// checkout script can be initialised. Configured via <c>Razorpay:KeyId</c>.
    /// </summary>
    string KeyId { get; }

    /// <summary>
    /// Razorpay Subscriptions plan ID to use when none is supplied explicitly.
    /// Configured via <c>Razorpay:DefaultSubscriptionPlanId</c>. Returns an
    /// empty string when not configured — callers must treat this as a
    /// configuration error when trying to create a subscription.
    /// </summary>
    string DefaultSubscriptionPlanId { get; }

    Task<RazorpayOrderResult> CreateOrderAsync(
        decimal amountInRupees,
        string receipt,
        string currency = "INR",
        Dictionary<string, string>? notes = null,
        CancellationToken ct = default);

    bool VerifyPaymentSignature(string orderId, string paymentId, string signature);
    bool VerifyWebhookSignature(string rawBody, string signatureHeader);

    Task<RazorpayPaymentDetail> GetPaymentDetailAsync(
        string razorpayPaymentId,
        CancellationToken ct = default);

    Task<RazorpayTransferResult> CreateTransferAsync(
        string accountNumber,
        string ifscCode,
        string beneficiaryName,
        decimal amountInRupees,
        string referenceId,
        CancellationToken ct = default);

    Task<RazorpayTransferDetail> GetTransferDetailAsync(
        string transferId,
        CancellationToken ct = default);

    Task<RazorpaySubscriptionResult> CreateSubscriptionAsync(
        string planId,
        string customerId,
        int totalCount,
        CancellationToken ct = default);

    Task<string> CreateCustomerAsync(
        string name,
        string email,
        string phone,
        CancellationToken ct = default);

    Task CancelSubscriptionAsync(string subscriptionId, CancellationToken ct = default);

    Task<RazorpayRefundResult> CreateRefundAsync(
        string razorpayPaymentId,
        decimal? amountInRupees,
        string reason,
        CancellationToken ct = default);
}
