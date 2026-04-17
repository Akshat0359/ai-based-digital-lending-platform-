using VelocityCredit.Domain.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Domain.Entities.Payments;

/// <summary>
/// Represents a single payment transaction — from initiation through Razorpay to final settlement.
/// Links a Razorpay payment to a specific EMI (or to a foreclosure/disbursement).
/// State machine: Initiated → Processing → Captured → Refunded, or Initiated/Processing → Failed.
/// </summary>
public class Payment : BaseEntity
{
    // ── Relationships ─────────────────────────────────────────────────────────
    public Guid LoanId { get; set; }
    public Guid? EmiId { get; set; }
    public Guid BorrowerId { get; set; }

    // ── Payment Identity ──────────────────────────────────────────────────────
    /// <summary>Format: VCP-{YYYYMMDD}-{sequence} (e.g., VCP-20260412-00001).</summary>
    public string PaymentNumber { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = MoneyConstants.DefaultCurrency;
    public PaymentType PaymentType { get; set; }
    public PaymentStatus Status { get; set; } = PaymentStatus.Initiated;

    // ── Razorpay Fields ───────────────────────────────────────────────────────
    public string? PaymentMethod { get; set; }
    public string? PaymentMethodDetail { get; set; }
    public string? RazorpayOrderId { get; set; }
    public string? RazorpayPaymentId { get; set; }
    public string? RazorpaySignature { get; set; }

    // ── Idempotency ───────────────────────────────────────────────────────────
    /// <summary>Idempotency key: "vc-emi-{loanId}-{installmentNumber}" or "vc-fc-{loanId}".</summary>
    public string Receipt { get; set; } = string.Empty;

    // ── Failure & Refund ──────────────────────────────────────────────────────
    public string? FailureReason { get; set; }
    public string? RefundId { get; set; }
    public decimal? RefundAmount { get; set; }
    public DateTime? RefundedAt { get; set; }

    // ── Gateway Fees ──────────────────────────────────────────────────────────
    public decimal? GatewayFee { get; set; }
    public decimal? GatewayTax { get; set; }

    // ── Orchestration ─────────────────────────────────────────────────────────
    public string? OrchestrationAudit { get; set; }

    // ── Timestamps ────────────────────────────────────────────────────────────
    public DateTime InitiatedAt { get; set; }
    public DateTime? CapturedAt { get; set; }
    public DateTime? SettledAt { get; set; }

    // ── Reconciliation ────────────────────────────────────────────────────────
    public ReconciliationStatus ReconciliationStatus { get; set; } = ReconciliationStatus.Pending;
    public string? ReconciliationNotes { get; set; }

    /// <summary>Links payment to the reconciliation report that last processed it.</summary>
    public Guid? ReconciliationReportId { get; set; }

    /// <summary>When the payment was last reconciled.</summary>
    public DateTimeOffset? ReconciledAt { get; set; }

    /// <summary>Admin user who performed/confirmed reconciliation.</summary>
    public Guid? ReconciledBy { get; set; }

    // ── Tracing ───────────────────────────────────────────────────────────────
    public Guid CorrelationId { get; set; } = Guid.NewGuid();

    // ── Navigation ────────────────────────────────────────────────────────────
    public ICollection<PaymentStatusHistory> StatusHistory { get; set; } = [];

    // ── Domain Methods ────────────────────────────────────────────────────────

    /// <summary>Transitions Initiated → Processing after Razorpay order is created.</summary>
    public void MarkAsProcessing(string razorpayOrderId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(razorpayOrderId);

        if (Status != PaymentStatus.Initiated)
            throw new InvalidOperationException(
                $"Cannot mark payment as Processing from status '{Status}'.");

        Status = PaymentStatus.Processing;
        RazorpayOrderId = razorpayOrderId;
    }

    /// <summary>
    /// Transitions Processing → Captured after Razorpay confirms capture.
    /// Idempotent: if RazorpayPaymentId already matches, returns without error.
    /// </summary>
    public void MarkAsCaptured(
        string razorpayPaymentId,
        string razorpaySignature,
        string? paymentMethod,
        string? paymentMethodDetail,
        DateTime capturedAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(razorpayPaymentId);
        ArgumentException.ThrowIfNullOrWhiteSpace(razorpaySignature);

        // Idempotent: already captured with same payment ID → no-op
        if (RazorpayPaymentId == razorpayPaymentId && Status == PaymentStatus.Captured)
            return;

        // Data corruption: different payment ID on same order
        if (RazorpayPaymentId is not null && RazorpayPaymentId != razorpayPaymentId)
            throw new InvalidOperationException(
                $"Payment already has RazorpayPaymentId '{RazorpayPaymentId}' but received '{razorpayPaymentId}'.");

        if (Status != PaymentStatus.Processing)
            throw new InvalidOperationException(
                $"Cannot capture payment from status '{Status}'.");

        Status = PaymentStatus.Captured;
        RazorpayPaymentId = razorpayPaymentId;
        RazorpaySignature = razorpaySignature;
        PaymentMethod = paymentMethod;
        PaymentMethodDetail = paymentMethodDetail;
        CapturedAt = capturedAt;
    }

    /// <summary>
    /// Transitions Failed → Initiated so a fresh Razorpay order can be attached
    /// to the same <see cref="Payment"/> row without violating the unique
    /// <c>Receipt</c> index. Clears the prior order id, failure reason, and
    /// gateway metadata. <see cref="InitiatedAt"/> is preserved so the audit
    /// trail keeps the original initiation timestamp. The caller must follow
    /// up with <see cref="MarkAsProcessing"/> using the new order id.
    /// </summary>
    public void PrepareRetry()
    {
        if (Status != PaymentStatus.Failed)
            throw new InvalidOperationException(
                $"Cannot retry payment from status '{Status}' — only Failed payments can be retried.");

        Status = PaymentStatus.Initiated;
        RazorpayOrderId = null;
        RazorpayPaymentId = null;
        RazorpaySignature = null;
        PaymentMethod = null;
        PaymentMethodDetail = null;
        FailureReason = null;
    }

    /// <summary>
    /// Transitions Initiated/Processing → Failed.
    /// Idempotent: if already Failed, ignores (Razorpay may send multiple failure webhooks).
    /// </summary>
    public void MarkAsFailed(string? failureReason)
    {
        if (Status == PaymentStatus.Failed)
            return;

        if (Status != PaymentStatus.Processing && Status != PaymentStatus.Initiated)
            throw new InvalidOperationException(
                $"Cannot fail payment from status '{Status}'.");

        Status = PaymentStatus.Failed;
        FailureReason = failureReason;
    }

    /// <summary>Transitions Captured → Refunded. Partial refunds allowed.</summary>
    public void Refund(string refundId, decimal refundAmount, DateTime refundedAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(refundId);

        if (Status == PaymentStatus.Refunded)
            throw new InvalidOperationException("Payment has already been refunded.");

        if (Status != PaymentStatus.Captured)
            throw new InvalidOperationException(
                $"Cannot refund payment from status '{Status}'.");

        if (refundAmount <= 0 || refundAmount > Amount)
            throw new ArgumentOutOfRangeException(
                nameof(refundAmount),
                $"Refund amount must be greater than 0 and less than or equal to {Amount}.");

        Status = PaymentStatus.Refunded;
        RefundId = refundId;
        RefundAmount = MoneyConstants.Round(refundAmount);
        RefundedAt = refundedAt;
    }

    /// <summary>Updates reconciliation status. Only allowed on Captured or Refunded payments.</summary>
    public void SetReconciliation(
        ReconciliationStatus status, Guid? reportId, Guid? reconciledBy, string? notes)
    {
        if (Status != PaymentStatus.Captured && Status != PaymentStatus.Refunded)
            throw new InvalidOperationException(
                $"Cannot reconcile payment in status '{Status}'.");

        ReconciliationStatus = status;
        ReconciliationReportId = reportId;
        ReconciledBy = reconciledBy;
        ReconciledAt = DateTimeOffset.UtcNow;
        ReconciliationNotes = notes;
    }

    /// <summary>Stores the serialised orchestration audit trail.</summary>
    public void SetOrchestrationAudit(string json)
    {
        OrchestrationAudit = json;
    }
}
