namespace VelocityCredit.Application.Abstractions.Models;

public record RazorpayOrderResult(
    string OrderId,
    long AmountInPaise,
    string Currency,
    string Receipt,
    string Status);

public record RazorpayPaymentDetail(
    string PaymentId,
    string? Method,
    string? Bank,
    string? Vpa,
    string? CardNetwork,
    long? Fee,
    long? Tax,
    DateTime? CapturedAt);

public record RazorpayTransferResult(
    string TransferId,
    string Status,
    long AmountInPaise);

public record RazorpayTransferDetail(
    string TransferId,
    string Status,
    string? UtrNumber,
    DateTime? CompletedAt,
    string? FailureReason);

public record RazorpaySubscriptionResult(
    string SubscriptionId,
    string CustomerId,
    string Status,
    string? ShortUrl);

public record RazorpayRefundResult(
    string RefundId,
    long AmountInPaise,
    string Status);

/// <summary>
/// Snapshot of the merchant's Razorpay current-account balance, surfaced from
/// <c>GET /v1/balance</c>. Used by the pre-disbursement balance check (§16.2)
/// and the daily <c>BalanceSnapshotJob</c> (§16.1).
/// </summary>
/// <param name="BalanceInRupees">Merchant balance in rupees, after fees/refunds/disputes.</param>
/// <param name="Currency">ISO 4217 code; today only <c>INR</c>.</param>
/// <param name="FetchedAt">UTC timestamp at which the snapshot was taken.</param>
public record RazorpayBalanceSnapshot(
    decimal BalanceInRupees,
    string Currency,
    DateTime FetchedAt);

/// <summary>
/// Razorpay's view of a refund row, used by <c>RefundReconcileJob</c> to
/// reconcile pending refunds when the <c>refund.processed</c> webhook is missed.
/// </summary>
public record RazorpayRefundDetail(
    string RefundId,
    string PaymentId,
    long AmountInPaise,
    string Status,
    string? Arn,
    string? FailureReason,
    DateTime? ProcessedAt);

/// <summary>
/// Evidence payload posted to <c>PUT /v1/disputes/{id}/contest</c>. Each
/// document URL must be a Razorpay-uploaded document ID (e.g. <c>doc_xxx</c>).
/// </summary>
public record DisputeEvidenceRequest(
    string? Summary,
    string? ShippingProofUrl,
    string? BillingProofUrl,
    string? CancellationProofUrl,
    string? CustomerCommunication,
    string? ProofOfServiceUrl,
    string? ExplanationLetter,
    string? RefundConfirmation,
    string? AccessActivityLog,
    string? OtherEvidence,
    IReadOnlyList<string>? OtherDocumentIds = null);
