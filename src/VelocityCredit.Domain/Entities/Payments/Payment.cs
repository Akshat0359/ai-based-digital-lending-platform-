using VelocityCredit.Domain.Common;
using VelocityCredit.Domain.Enums;
using RefundEntity = VelocityCredit.Domain.Entities.Payments.Refund;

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

    /// <summary>
    /// First-class refunds against this payment. Populated as Phase-02 EF mapping is added;
    /// <see cref="RegisterRefund"/> recalculates <see cref="Status"/> from this collection.
    /// </summary>
    public ICollection<Refund> Refunds { get; set; } = [];

    /// <summary>Disputes raised against this payment (rare).</summary>
    public ICollection<Dispute> Disputes { get; set; } = [];

    // ── Computed ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Sum of <see cref="RefundStatus.Processed"/> refunds, computed from
    /// <see cref="Refunds"/>. Replaces the legacy <see cref="RefundAmount"/> column
    /// over the course of Phase 02 (the column is back-filled and dropped by migration).
    /// </summary>
    public decimal TotalRefundedAmount =>
        MoneyConstants.Round(
            Refunds is null
                ? 0m
                : Refunds.Where(r => r.Status == RefundStatus.Processed).Sum(r => r.Amount));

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

        if (Status != PaymentStatus.Captured && Status != PaymentStatus.PartiallyRefunded)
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

    /// <summary>Updates reconciliation status. Only allowed on Captured, PartiallyRefunded or Refunded payments.</summary>
    public void SetReconciliation(
        ReconciliationStatus status, Guid? reportId, Guid? reconciledBy, string? notes)
    {
        if (Status != PaymentStatus.Captured
            && Status != PaymentStatus.Refunded
            && Status != PaymentStatus.PartiallyRefunded)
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

    /// <summary>
    /// Creates and attaches a new <see cref="Refund"/> request against this payment, validating
    /// that the requested amount fits within the un-refunded balance (counting both already-processed
    /// and still-pending refunds). The returned refund starts in <see cref="RefundStatus.Initiated"/>.
    /// </summary>
    /// <remarks>
    /// This is the entry point for admin-initiated refunds. The companion <see cref="RegisterRefund"/>
    /// re-evaluates this payment's <see cref="Status"/> when a refund eventually transitions to
    /// <see cref="RefundStatus.Processed"/>.
    /// </remarks>
    public Refund CreateRefund(
        decimal amount,
        string reason,
        Guid initiatedBy,
        DateTime initiatedAt)
    {
        if (Status != PaymentStatus.Captured && Status != PaymentStatus.PartiallyRefunded)
            throw new InvalidOperationException(
                $"Cannot refund payment in status '{Status}'.");

        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Refund amount must be greater than 0.");

        var alreadyClaimed = Refunds is null
            ? 0m
            : Refunds
                .Where(r => r.Status is RefundStatus.Initiated or RefundStatus.Pending or RefundStatus.Processed)
                .Sum(r => r.Amount);

        var remaining = MoneyConstants.Round(Amount - alreadyClaimed);
        if (amount > remaining)
            throw new ArgumentOutOfRangeException(
                nameof(amount),
                $"Refund amount {amount:0.00} exceeds remaining refundable balance {remaining:0.00} on payment {Id}.");

        var refund = RefundEntity.Initiate(Id, amount, Currency, reason, initiatedBy, initiatedAt);
        Refunds ??= new List<Refund>();
        Refunds.Add(refund);
        return refund;
    }

    /// <summary>
    /// Recalculates this payment's <see cref="Status"/> in response to a refund moving to
    /// <see cref="RefundStatus.Processed"/>. The state machine is:
    /// <list type="bullet">
    ///   <item>sum of processed refunds == 0  → status unchanged</item>
    ///   <item>0 &lt; sum &lt; <see cref="Amount"/> → <see cref="PaymentStatus.PartiallyRefunded"/></item>
    ///   <item>sum == <see cref="Amount"/> → <see cref="PaymentStatus.Refunded"/></item>
    /// </list>
    /// Idempotent: safe to call multiple times. Refusing to over-refund is enforced by
    /// <see cref="CreateRefund"/>; if the invariant is violated externally, this method throws.
    /// </summary>
    /// <param name="refund">
    /// The refund whose status just changed. Must already be attached via <see cref="Refunds"/>
    /// or referenced by <see cref="Refund.PaymentId"/> equal to this payment's <see cref="BaseEntity.Id"/>.
    /// </param>
    public void RegisterRefund(Refund refund)
    {
        ArgumentNullException.ThrowIfNull(refund);
        if (refund.PaymentId != Id)
            throw new ArgumentException(
                $"Refund {refund.Id} belongs to payment {refund.PaymentId}, not {Id}.",
                nameof(refund));

        if (Status is not (PaymentStatus.Captured or PaymentStatus.PartiallyRefunded or PaymentStatus.Refunded))
            throw new InvalidOperationException(
                $"Cannot register a refund against payment in status '{Status}'.");

        // Ensure the refund is attached to the navigation collection so TotalRefundedAmount is consistent.
        Refunds ??= new List<Refund>();
        if (!Refunds.Any(r => r.Id == refund.Id))
            Refunds.Add(refund);

        var processedTotal = TotalRefundedAmount;

        if (processedTotal < 0m)
            throw new InvalidOperationException("Refund total cannot be negative.");
        if (processedTotal > Amount)
            throw new InvalidOperationException(
                $"Sum of processed refunds {processedTotal:0.00} exceeds payment amount {Amount:0.00}.");

        if (processedTotal == Amount)
        {
            Status = PaymentStatus.Refunded;
            // Mirror onto the legacy single-refund columns for code paths still reading them.
            if (refund.Status == RefundStatus.Processed)
            {
                RefundId = refund.RazorpayRefundId ?? RefundId;
                RefundAmount = processedTotal;
                RefundedAt = refund.ProcessedAt ?? RefundedAt;
            }
            return;
        }

        if (processedTotal > 0m)
        {
            Status = PaymentStatus.PartiallyRefunded;
            if (refund.Status == RefundStatus.Processed)
            {
                RefundId = refund.RazorpayRefundId ?? RefundId;
                RefundAmount = processedTotal;
                RefundedAt = refund.ProcessedAt ?? RefundedAt;
            }
            return;
        }

        // processedTotal == 0 → no Processed refunds yet (e.g. only Initiated/Pending/Failed).
        // Leave Status unchanged.
    }
}
