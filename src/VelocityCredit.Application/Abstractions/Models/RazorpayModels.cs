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
