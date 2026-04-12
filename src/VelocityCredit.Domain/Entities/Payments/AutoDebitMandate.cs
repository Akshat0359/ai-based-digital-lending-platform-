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
    public string Frequency { get; set; } = "monthly";
    /// <summary>"emandate", "nach", or "upi_autopay".</summary>
    public string? AuthType { get; set; }
    public string? BankAccountLast4 { get; set; }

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
}
