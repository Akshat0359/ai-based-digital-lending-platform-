using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Contracts.Payments;

/// <summary>Returned after creating a Razorpay order.</summary>
public sealed class PaymentOrderDto
{
    public Guid PaymentId { get; init; }
    public string RazorpayOrderId { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public string Currency { get; init; } = "INR";
    public string Receipt { get; init; } = string.Empty;
    public string KeyId { get; init; } = string.Empty;
}

/// <summary>Returned after client-side signature verification.</summary>
public sealed class PaymentVerificationDto
{
    public bool IsValid { get; init; }
    public Guid PaymentId { get; init; }
}

/// <summary>Payment summary for list views.</summary>
public sealed class PaymentSummaryDto
{
    public Guid Id { get; init; }
    public string PaymentNumber { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public PaymentStatus Status { get; init; }
    public PaymentType PaymentType { get; init; }
    public string? PaymentMethod { get; init; }
    public DateTime? CapturedAt { get; init; }
    public string LoanNumber { get; init; } = string.Empty;
}

/// <summary>Full payment detail view.</summary>
public sealed class PaymentDetailDto
{
    public Guid Id { get; init; }
    public string PaymentNumber { get; init; } = string.Empty;
    public Guid LoanId { get; init; }
    public Guid? EmiId { get; init; }
    public decimal Amount { get; init; }
    public string Currency { get; init; } = string.Empty;
    public PaymentStatus Status { get; init; }
    public PaymentType PaymentType { get; init; }
    public string? PaymentMethod { get; init; }
    public string? PaymentMethodDetail { get; init; }
    public string? RazorpayOrderId { get; init; }
    public string? RazorpayPaymentId { get; init; }
    public string Receipt { get; init; } = string.Empty;
    public string? FailureReason { get; init; }
    public string? RefundId { get; init; }
    public decimal? RefundAmount { get; init; }
    public DateTime? RefundedAt { get; init; }
    public decimal? GatewayFee { get; init; }
    public decimal? GatewayTax { get; init; }
    public DateTime InitiatedAt { get; init; }
    public DateTime? CapturedAt { get; init; }
    public DateTime? SettledAt { get; init; }
    public ReconciliationStatus ReconciliationStatus { get; init; }
    public List<PaymentStatusHistoryDto> StatusHistory { get; init; } = [];
    public byte[] RowVersion { get; init; } = [];
}

/// <summary>Payment status history entry.</summary>
public sealed class PaymentStatusHistoryDto
{
    public PaymentStatus FromStatus { get; init; }
    public PaymentStatus ToStatus { get; init; }
    public string ChangedBy { get; init; } = string.Empty;
    public DateTime ChangedAt { get; init; }
    public string? Notes { get; init; }
}

/// <summary>Payment receipt for PDF generation.</summary>
public sealed class PaymentReceiptDto
{
    public string PaymentNumber { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public DateTime Date { get; init; }
    public string LoanNumber { get; init; } = string.Empty;
    public int? EmiInstallmentNumber { get; init; }
    public string? PaymentMethod { get; init; }
    public PaymentStatus Status { get; init; }
}

/// <summary>Disbursement transfer status.</summary>
public sealed class DisbursementTransferDto
{
    public Guid Id { get; init; }
    public Guid LoanId { get; init; }
    public decimal Amount { get; init; }
    public DisbursementStatus Status { get; init; }
    public string? UtrNumber { get; init; }
    public string BeneficiaryName { get; init; } = string.Empty;
    public string MaskedAccountNumber { get; init; } = string.Empty;
    public string BeneficiaryIfsc { get; init; } = string.Empty;
    public string? FailureReason { get; init; }
    public DateTime InitiatedAt { get; init; }
    public DateTime? CompletedAt { get; init; }
    public string InitiatedBy { get; init; } = string.Empty;
    /// <summary>
    /// Whether the latest mutation arrived via the live webhook (preferred) or
    /// was filled in by the polling fallback. Phase 03 §22.4 / §23.7.
    /// </summary>
    public DisbursementSource Source { get; init; } = DisbursementSource.Webhook;
    public byte[] RowVersion { get; init; } = [];
}

/// <summary>Auto-debit mandate status.</summary>
public sealed class AutoDebitMandateDto
{
    public Guid Id { get; init; }
    public Guid LoanId { get; init; }
    public MandateStatus Status { get; init; }
    public decimal MaxAmount { get; init; }
    public string Frequency { get; init; } = string.Empty;
    public string? AuthType { get; init; }
    public string? BankAccountLast4 { get; init; }
    public DateTime? AuthenticatedAt { get; init; }
    public DateTime? ActivatedAt { get; init; }
    public DateOnly? NextDebitDate { get; init; }
    public byte[] RowVersion { get; init; } = [];
}

/// <summary>Auto-debit setup result with authorization URL.</summary>
public sealed class AutoDebitSetupDto
{
    public string SubscriptionId { get; init; } = string.Empty;
    public string AuthorizationUrl { get; init; } = string.Empty;
}

/// <summary>
/// Summary row for the admin Webhook Inbox list. Phase 02 §10.5.
/// </summary>
public sealed class WebhookEventSummaryDto
{
    public Guid Id { get; init; }
    public string RazorpayEventId { get; init; } = string.Empty;
    public string EventType { get; init; } = string.Empty;
    public WebhookEventStatus Status { get; init; }
    public DateTime ReceivedAt { get; init; }
    public DateTime? ProcessedAt { get; init; }
    public int AttemptCount { get; init; }
    public string? RelatedEntityType { get; init; }
    public Guid? RelatedEntityId { get; init; }
}

/// <summary>
/// Full webhook event detail including the verified raw body. Phase 02 §10.5.
/// </summary>
public sealed class WebhookEventDetailDto
{
    public Guid Id { get; init; }
    public string RazorpayEventId { get; init; } = string.Empty;
    public string EventType { get; init; } = string.Empty;
    public string? AccountId { get; init; }
    public string RawBody { get; init; } = string.Empty;
    public string Signature { get; init; } = string.Empty;
    public WebhookEventStatus Status { get; init; }
    public DateTime ReceivedAt { get; init; }
    public DateTime? ProcessedAt { get; init; }
    public int AttemptCount { get; init; }
    public string? LastError { get; init; }
    public string? RelatedEntityType { get; init; }
    public Guid? RelatedEntityId { get; init; }
}
