using VelocityCredit.Domain.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Domain.Entities.Payments;

/// <summary>
/// A customer-initiated chargeback raised through their issuer against a captured
/// <see cref="Payment"/>. Tracked through Razorpay's <c>payment.dispute.*</c> webhooks.
/// </summary>
/// <remarks>
/// State machine (see <c>01-OVERVIEW_AND_DOMAIN.md</c> §6.3):
/// <code>
/// Open → UnderReview → Won
///                    → Lost
///    └──────────────→ Closed   (no evidence required, e.g. fraud chargeback closed by issuer)
/// </code>
/// </remarks>
public class Dispute : BaseEntity
{
    // ── Relationships ─────────────────────────────────────────────────────────
    public Guid PaymentId { get; set; }
    public Payment? Payment { get; set; }

    // ── Razorpay Identity ─────────────────────────────────────────────────────
    /// <summary>Unique dispute id from Razorpay (e.g. <c>disp_xxx</c>).</summary>
    public string RazorpayDisputeId { get; set; } = string.Empty;

    // ── Money ─────────────────────────────────────────────────────────────────
    /// <summary>The disputed amount.</summary>
    public decimal Amount { get; set; }

    public string Currency { get; set; } = MoneyConstants.DefaultCurrency;

    // ── Dispute Details ───────────────────────────────────────────────────────
    /// <summary>Razorpay-supplied reason code (e.g. <c>fraud</c>, <c>product_not_received</c>).</summary>
    public string Reason { get; set; } = string.Empty;

    public DisputeStatus Status { get; set; } = DisputeStatus.Open;

    public DateTime RaisedAt { get; set; }

    /// <summary>Razorpay deadline for evidence submission.</summary>
    public DateTime? RespondBy { get; set; }

    // ── Evidence ──────────────────────────────────────────────────────────────
    /// <summary>FK to the existing <c>Document</c> entity (uploaded evidence).</summary>
    public Guid? EvidenceDocumentId { get; set; }

    public DateTime? EvidenceSubmittedAt { get; set; }

    // ── Resolution ────────────────────────────────────────────────────────────
    /// <summary>Razorpay's final note when the dispute is closed.</summary>
    public string? Resolution { get; set; }

    public DateTime? ResolvedAt { get; set; }

    // ── Domain Methods ────────────────────────────────────────────────────────

    /// <summary>Factory for a freshly-raised dispute.</summary>
    public static Dispute Open(
        Guid paymentId,
        string razorpayDisputeId,
        decimal amount,
        string currency,
        string reason,
        DateTime raisedAt,
        DateTime? respondBy = null)
    {
        if (paymentId == Guid.Empty)
            throw new ArgumentException("PaymentId must be supplied.", nameof(paymentId));
        ArgumentException.ThrowIfNullOrWhiteSpace(razorpayDisputeId);
        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Dispute amount must be greater than 0.");
        ArgumentException.ThrowIfNullOrWhiteSpace(currency);
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        return new Dispute
        {
            PaymentId = paymentId,
            RazorpayDisputeId = razorpayDisputeId,
            Amount = MoneyConstants.Round(amount),
            Currency = currency,
            Reason = reason,
            Status = DisputeStatus.Open,
            RaisedAt = raisedAt,
            RespondBy = respondBy,
        };
    }

    /// <summary>
    /// Submits evidence and transitions <see cref="DisputeStatus.Open"/>
    /// → <see cref="DisputeStatus.UnderReview"/>.
    /// </summary>
    public void SubmitEvidence(Guid evidenceDocumentId, DateTime submittedAt)
    {
        if (evidenceDocumentId == Guid.Empty)
            throw new ArgumentException("EvidenceDocumentId must be supplied.", nameof(evidenceDocumentId));

        if (Status != DisputeStatus.Open)
            throw new InvalidOperationException(
                $"Cannot submit evidence on a dispute in status '{Status}'.");

        EvidenceDocumentId = evidenceDocumentId;
        EvidenceSubmittedAt = submittedAt;
        Status = DisputeStatus.UnderReview;
    }

    /// <summary>
    /// Transitions <see cref="DisputeStatus.Open"/> or <see cref="DisputeStatus.UnderReview"/>
    /// → <see cref="DisputeStatus.Won"/>. The Open path covers low-value or
    /// no-evidence-required disputes Razorpay decides in our favour automatically.
    /// </summary>
    public void MarkWon(string? resolution, DateTime resolvedAt)
    {
        if (Status is not (DisputeStatus.UnderReview or DisputeStatus.Open))
            throw new InvalidOperationException(
                $"Cannot mark dispute as Won from status '{Status}'.");

        Status = DisputeStatus.Won;
        Resolution = resolution;
        ResolvedAt = resolvedAt;
    }

    /// <summary>
    /// Transitions <see cref="DisputeStatus.Open"/> or <see cref="DisputeStatus.UnderReview"/>
    /// → <see cref="DisputeStatus.Lost"/>.
    /// </summary>
    public void MarkLost(string? resolution, DateTime resolvedAt)
    {
        if (Status is not (DisputeStatus.UnderReview or DisputeStatus.Open))
            throw new InvalidOperationException(
                $"Cannot mark dispute as Lost from status '{Status}'.");

        Status = DisputeStatus.Lost;
        Resolution = resolution;
        ResolvedAt = resolvedAt;
    }

    /// <summary>
    /// Transitions <see cref="DisputeStatus.Open"/> or <see cref="DisputeStatus.UnderReview"/>
    /// → <see cref="DisputeStatus.Closed"/> (e.g. issuer withdrew the chargeback).
    /// Idempotent on re-application.
    /// </summary>
    public void Close(string? resolution, DateTime closedAt)
    {
        if (Status == DisputeStatus.Closed)
            return; // idempotent — closure events may be redelivered

        if (Status is DisputeStatus.Won or DisputeStatus.Lost)
            throw new InvalidOperationException(
                $"Cannot close a dispute that has already been resolved as '{Status}'.");

        Status = DisputeStatus.Closed;
        Resolution = resolution;
        ResolvedAt = closedAt;
    }
}
