using VelocityCredit.Domain.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Domain.Entities.Payments;

/// <summary>
/// Represents an e-NACH mandate (Standing Instruction) for automatic EMI deduction
/// via Razorpay Subscriptions API. One active mandate per loan at a time.
/// State machine: Created → Authenticated → Active ⇄ Paused → Cancelled/Expired.
/// </summary>
public class AutoDebitMandate : BaseEntity
{
    // ── Relationships ─────────────────────────────────────────────────────────
    public Guid LoanId { get; set; }
    public Guid BorrowerId { get; set; }

    // ── Status ────────────────────────────────────────────────────────────────
    public MandateStatus Status { get; set; } = MandateStatus.Created;

    // ── Razorpay Fields ───────────────────────────────────────────────────────
    public string? RazorpaySubscriptionId { get; set; }
    public string? RazorpayCustomerId { get; set; }

    // ── Mandate Terms ─────────────────────────────────────────────────────────
    /// <summary>Maximum debit amount per cycle (set to EMI + buffer for late fees).</summary>
    public decimal MaxAmount { get; set; }

    /// <summary>
    /// Per-product override of the default max-amount (default rule: 1.5× EMI). Closes gap §6.17.
    /// When set, validators must enforce this cap instead of <see cref="MaxAmount"/>.
    /// </summary>
    public decimal? MaxAmountOverride { get; set; }

    public string Frequency { get; set; } = "monthly";
    /// <summary>"emandate", "nach", or "upi_autopay".</summary>
    public string? AuthType { get; set; }
    public string? BankAccountLast4 { get; set; }

    /// <summary>FK to the borrower's e-mandate consent <c>Document</c> captured at setup time. Closes gap §6.12.</summary>
    public Guid? ConsentDocumentId { get; set; }

    // ── Charge Telemetry ──────────────────────────────────────────────────────
    /// <summary>UTC timestamp of the most recently observed <c>subscription.charged</c> event.</summary>
    public DateTime? LastChargedAt { get; set; }

    /// <summary>Amount of the most recent successful charge (INR).</summary>
    public decimal? LastChargeAmount { get; set; }

    /// <summary>Total number of successful charges observed against this mandate.</summary>
    public int TotalChargedCount { get; set; }

    // ── Timestamps ────────────────────────────────────────────────────────────
    public DateTime? AuthenticatedAt { get; set; }
    public DateTime? ActivatedAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancellationReason { get; set; }
    public DateOnly? NextDebitDate { get; set; }

    // ── Domain Methods ────────────────────────────────────────────────────────

    /// <summary>Transitions Created → Authenticated after user completes e-mandate auth.</summary>
    public void Authenticate(
        string razorpaySubscriptionId,
        string razorpayCustomerId,
        string authType,
        string? bankAccountLast4,
        DateTime authenticatedAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(razorpaySubscriptionId);
        ArgumentException.ThrowIfNullOrWhiteSpace(razorpayCustomerId);
        ArgumentException.ThrowIfNullOrWhiteSpace(authType);

        if (Status != MandateStatus.Created)
            throw new InvalidOperationException(
                $"Cannot authenticate mandate from status '{Status}'.");

        Status = MandateStatus.Authenticated;
        RazorpaySubscriptionId = razorpaySubscriptionId;
        RazorpayCustomerId = razorpayCustomerId;
        AuthType = authType;
        BankAccountLast4 = bankAccountLast4;
        AuthenticatedAt = authenticatedAt;
    }

    /// <summary>Transitions Authenticated → Active when first debit cycle starts.</summary>
    public void Activate(DateTime activatedAt, DateOnly nextDebitDate)
    {
        if (Status != MandateStatus.Authenticated)
            throw new InvalidOperationException(
                $"Cannot activate mandate from status '{Status}'.");

        Status = MandateStatus.Active;
        ActivatedAt = activatedAt;
        NextDebitDate = nextDebitDate;
    }

    /// <summary>Transitions Active → Paused (temporarily suspend auto-debits).</summary>
    public void Pause()
    {
        if (Status != MandateStatus.Active)
            throw new InvalidOperationException(
                $"Cannot pause mandate from status '{Status}'.");

        Status = MandateStatus.Paused;
    }

    /// <summary>Transitions Paused → Active (resume auto-debits).</summary>
    public void Resume(DateOnly nextDebitDate)
    {
        if (Status != MandateStatus.Paused)
            throw new InvalidOperationException(
                $"Cannot resume mandate from status '{Status}'.");

        Status = MandateStatus.Active;
        NextDebitDate = nextDebitDate;
    }

    /// <summary>Permanently cancels the mandate. Not allowed if already Cancelled or Expired.</summary>
    public void Cancel(string reason, DateTime cancelledAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        if (Status == MandateStatus.Cancelled || Status == MandateStatus.Expired)
            throw new InvalidOperationException(
                $"Cannot cancel mandate from status '{Status}'.");

        Status = MandateStatus.Cancelled;
        CancellationReason = reason;
        CancelledAt = cancelledAt;
    }

    /// <summary>Expires the mandate (when loan is closed). Only from Active or Paused.</summary>
    public void Expire()
    {
        if (Status != MandateStatus.Active && Status != MandateStatus.Paused)
            throw new InvalidOperationException(
                $"Cannot expire mandate from status '{Status}'.");

        Status = MandateStatus.Expired;
    }

    /// <summary>
    /// The cap actually enforced for the next debit: <see cref="MaxAmountOverride"/> if set,
    /// otherwise <see cref="MaxAmount"/>. Closes gap §6.17.
    /// </summary>
    public decimal EffectiveMaxAmount =>
        MaxAmountOverride is { } overrideValue && overrideValue > 0
            ? overrideValue
            : MaxAmount;

    /// <summary>
    /// Records a successful charge observed via <c>subscription.charged</c>.
    /// Updates <see cref="LastChargedAt"/>, <see cref="LastChargeAmount"/>, and
    /// <see cref="TotalChargedCount"/>. Validates that the mandate is in a state
    /// that legitimately permits a charge (Active) and that the charge does not
    /// exceed the effective cap.
    /// </summary>
    public void RecordCharge(decimal chargeAmount, DateTime chargedAt)
    {
        if (chargeAmount <= 0)
            throw new ArgumentOutOfRangeException(nameof(chargeAmount), "Charge amount must be greater than 0.");

        // Per the cross-cutting concerns doc (§7), a charge before the mandate is Active is a
        // state-machine fault. The dispatcher will park the webhook event for manual review.
        if (Status != MandateStatus.Active)
            throw new InvalidOperationException(
                $"Cannot record a charge against mandate in status '{Status}'.");

        var cap = EffectiveMaxAmount;
        if (cap > 0 && chargeAmount > cap)
            throw new InvalidOperationException(
                $"Charge amount {chargeAmount:0.00} exceeds mandate cap {cap:0.00}.");

        LastChargedAt = chargedAt;
        LastChargeAmount = chargeAmount;
        TotalChargedCount++;
    }
}
