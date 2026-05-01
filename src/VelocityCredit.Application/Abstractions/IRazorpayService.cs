using VelocityCredit.Application.Abstractions.Models;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Abstractions;

/// <summary>
/// Abstracts Razorpay payment gateway operations.
/// </summary>
public interface IRazorpayService
{
    /// <summary>
    /// The operating mode (Mock | Sandbox | Live). Surfaced so upstream services
    /// can shape behaviour (e.g. log redaction, IP allow-list enforcement) without
    /// re-resolving <c>IOptions&lt;RazorpayOptions&gt;</c>. See Phase 02 §9.1.
    /// </summary>
    RazorpayMode Mode { get; }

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

    /// <summary>
    /// Fetches the latest state of a Razorpay subscription including the
    /// hosted authorisation <c>short_url</c>. Used by Phase 03 §22.2 (B2)
    /// "resume setup" to surface the existing URL without creating a new
    /// subscription.
    /// </summary>
    Task<RazorpaySubscriptionResult> GetSubscriptionAsync(string subscriptionId, CancellationToken ct = default);

    /// <summary>
    /// Pauses an active Razorpay subscription. Calls <c>POST /v1/subscriptions/{id}/pause</c>.
    /// Phase 02 §11.9.
    /// </summary>
    Task PauseSubscriptionAsync(string subscriptionId, CancellationToken ct = default);

    /// <summary>
    /// Resumes a paused Razorpay subscription. Calls <c>POST /v1/subscriptions/{id}/resume</c>.
    /// Phase 02 §11.9.
    /// </summary>
    Task ResumeSubscriptionAsync(string subscriptionId, CancellationToken ct = default);

    Task<RazorpayRefundResult> CreateRefundAsync(
        string razorpayPaymentId,
        decimal? amountInRupees,
        string reason,
        CancellationToken ct = default);

    /// <summary>
    /// Fetches the latest state of a refund from Razorpay. Used by
    /// <c>RefundReconcileJob</c> as a defence-in-depth fallback for missed
    /// <c>refund.processed</c> webhooks. Phase 02 §13.3.
    /// </summary>
    Task<RazorpayRefundDetail> GetRefundDetailAsync(
        string razorpayRefundId,
        CancellationToken ct = default);

    /// <summary>
    /// Fetches the merchant's current Razorpay balance (rupees). Used by the
    /// pre-disbursement balance check and the daily balance-snapshot job.
    /// Phase 02 §9.1, §16.1, §16.2.
    /// </summary>
    Task<RazorpayBalanceSnapshot> GetMerchantBalanceAsync(CancellationToken ct = default);

    /// <summary>
    /// Submits dispute evidence to Razorpay via <c>PUT /v1/disputes/{id}/contest</c>.
    /// Phase 02 §14.4.
    /// </summary>
    Task SubmitDisputeEvidenceAsync(
        string razorpayDisputeId,
        DisputeEvidenceRequest request,
        CancellationToken ct = default);
}
