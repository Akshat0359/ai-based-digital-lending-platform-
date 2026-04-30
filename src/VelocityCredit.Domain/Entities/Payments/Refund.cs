using VelocityCredit.Domain.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Domain.Entities.Payments;

/// <summary>
/// First-class refund entity: a refund attempt against a captured <see cref="Payment"/>.
/// One <see cref="Payment"/> may have many refunds (full or partial) at different stages
/// of the Razorpay refund lifecycle.
/// </summary>
/// <remarks>
/// <para>State machine (see <c>01-OVERVIEW_AND_DOMAIN.md</c> §6.2):</para>
/// <code>
/// Initiated → Pending → Processed
///     │           │
///     └───────────┴──→ Failed
/// </code>
/// <para>
/// Side-effect rules (§3.2): the parent <see cref="Payment"/> recalculates its
/// <see cref="PaymentStatus"/> via <see cref="Payment.RegisterRefund"/> whenever a
/// <see cref="Refund"/> moves to <see cref="RefundStatus.Processed"/>.
/// </para>
/// </remarks>
public class Refund : BaseEntity
{
    // ── Relationships ─────────────────────────────────────────────────────────
    public Guid PaymentId { get; set; }

    /// <summary>Navigation back to the parent payment. Optional for ORM hydration.</summary>
    public Payment? Payment { get; set; }

    // ── Razorpay Identity ─────────────────────────────────────────────────────
    /// <summary>Populated after Razorpay accepts the refund request (e.g. <c>rfnd_xxx</c>).</summary>
    public string? RazorpayRefundId { get; set; }

    // ── Money ─────────────────────────────────────────────────────────────────
    /// <summary>Positive; must be ≤ <c>Payment.Amount − Σ(prior refunds)</c>.</summary>
    public decimal Amount { get; set; }

    /// <summary>Currency inherited from the parent <see cref="Payment"/>.</summary>
    public string Currency { get; set; } = MoneyConstants.DefaultCurrency;

    // ── Status ────────────────────────────────────────────────────────────────
    public RefundStatus Status { get; set; } = RefundStatus.Initiated;

    // ── Audit ─────────────────────────────────────────────────────────────────
    /// <summary>Free-text reason captured from the admin (max 512 chars).</summary>
    public string Reason { get; set; } = string.Empty;

    /// <summary>Admin user ID that initiated the refund.</summary>
    public Guid InitiatedBy { get; set; }

    public DateTime InitiatedAt { get; set; }

    /// <summary>Set from the <c>refund.processed</c> webhook.</summary>
    public DateTime? ProcessedAt { get; set; }

    /// <summary>Set from the <c>refund.failed</c> webhook.</summary>
    public string? FailureReason { get; set; }

    /// <summary>Bank Acquirer Reference Number, if/when issued by the network.</summary>
    public string? ArnNumber { get; set; }

    // ── Domain Methods ────────────────────────────────────────────────────────

    /// <summary>
    /// Factory for a brand-new refund row in <see cref="RefundStatus.Initiated"/>.
    /// Performs basic invariant checks (positive amount, non-blank reason and currency,
    /// non-empty <paramref name="paymentId"/> / <paramref name="initiatedBy"/>) but does
    /// <em>not</em> verify the cap against other refunds — that responsibility lives on
    /// <see cref="Payment.CreateRefund"/>, which is the supported entry point for
    /// admin-initiated refunds and rejects amounts that exceed the un-refunded balance.
    /// </summary>
    public static Refund Initiate(
        Guid paymentId,
        decimal amount,
        string currency,
        string reason,
        Guid initiatedBy,
        DateTime initiatedAt)
    {
        if (paymentId == Guid.Empty)
            throw new ArgumentException("PaymentId must be supplied.", nameof(paymentId));
        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Refund amount must be greater than 0.");
        ArgumentException.ThrowIfNullOrWhiteSpace(currency);
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        if (reason.Length > 512)
            throw new ArgumentException("Refund reason cannot exceed 512 characters.", nameof(reason));
        // Note: InitiatedBy may be Guid.Empty for Razorpay-initiated auto-refunds
        // (e.g. failed-payment automatic refund) where no admin user is available.
        // Admin-initiated refunds always supply a valid user id.

        return new Refund
        {
            PaymentId = paymentId,
            Amount = MoneyConstants.Round(amount),
            Currency = currency,
            Reason = reason,
            InitiatedBy = initiatedBy,
            InitiatedAt = initiatedAt,
            Status = RefundStatus.Initiated,
        };
    }

    /// <summary>Transitions <see cref="RefundStatus.Initiated"/> → <see cref="RefundStatus.Pending"/>.</summary>
    public void MarkPending(string razorpayRefundId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(razorpayRefundId);

        if (RazorpayRefundId is not null && RazorpayRefundId != razorpayRefundId)
            throw new InvalidOperationException(
                $"Refund already has RazorpayRefundId '{RazorpayRefundId}' but received '{razorpayRefundId}'.");

        if (Status != RefundStatus.Initiated)
            throw new InvalidOperationException(
                $"Cannot mark refund as Pending from status '{Status}'.");

        Status = RefundStatus.Pending;
        RazorpayRefundId = razorpayRefundId;
    }

    /// <summary>
    /// Transitions <see cref="RefundStatus.Pending"/> (or, for synchronous test paths,
    /// <see cref="RefundStatus.Initiated"/>) → <see cref="RefundStatus.Processed"/>.
    /// Idempotent: re-applying <see cref="MarkProcessed"/> with the same Razorpay ID is a no-op.
    /// </summary>
    public void MarkProcessed(string razorpayRefundId, DateTime processedAt, string? arnNumber = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(razorpayRefundId);

        if (Status == RefundStatus.Processed)
        {
            if (RazorpayRefundId == razorpayRefundId)
                return; // idempotent
            throw new InvalidOperationException(
                $"Refund already processed under '{RazorpayRefundId}', cannot apply '{razorpayRefundId}'.");
        }

        if (Status is not (RefundStatus.Pending or RefundStatus.Initiated))
            throw new InvalidOperationException(
                $"Cannot process refund from status '{Status}'.");

        if (RazorpayRefundId is not null && RazorpayRefundId != razorpayRefundId)
            throw new InvalidOperationException(
                $"Refund already has RazorpayRefundId '{RazorpayRefundId}' but received '{razorpayRefundId}'.");

        Status = RefundStatus.Processed;
        RazorpayRefundId = razorpayRefundId;
        ProcessedAt = processedAt;
        if (!string.IsNullOrWhiteSpace(arnNumber))
            ArnNumber = arnNumber;
    }

    /// <summary>
    /// Transitions <see cref="RefundStatus.Initiated"/> or <see cref="RefundStatus.Pending"/>
    /// → <see cref="RefundStatus.Failed"/>. Cannot fail an already-processed refund.
    /// </summary>
    public void MarkFailed(string failureReason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(failureReason);

        if (Status == RefundStatus.Processed)
            throw new InvalidOperationException("Cannot fail a refund that has already been processed.");

        if (Status == RefundStatus.Failed)
            return; // idempotent

        Status = RefundStatus.Failed;
        FailureReason = failureReason;
    }
}
