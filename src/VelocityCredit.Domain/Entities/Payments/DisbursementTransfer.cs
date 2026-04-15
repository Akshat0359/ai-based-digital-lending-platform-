using VelocityCredit.Domain.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Domain.Entities.Payments;

/// <summary>
/// Tracks fund transfer from Velocity Credit to borrower's bank account via Razorpay Routes API.
/// Separate from Payment: disbursement is an outbound transfer (platform → borrower),
/// whereas Payment is an inbound collection (borrower → platform).
/// One disbursement per loan (unique constraint on LoanId).
/// </summary>
public class DisbursementTransfer : BaseEntity
{
    // ── Relationships ─────────────────────────────────────────────────────────
    public Guid LoanId { get; set; }
    public Guid BorrowerId { get; set; }

    // ── Transfer Details ──────────────────────────────────────────────────────
    public decimal Amount { get; set; }
    public DisbursementStatus Status { get; set; } = DisbursementStatus.Initiated;

    // ── Razorpay Fields ───────────────────────────────────────────────────────
    public string? RazorpayTransferId { get; set; }
    public string? RazorpayPayoutId { get; set; }
    /// <summary>Universal Transaction Reference — bank settlement proof.</summary>
    public string? UtrNumber { get; set; }

    // ── Beneficiary Details ───────────────────────────────────────────────────
    public string BeneficiaryName { get; set; } = string.Empty;
    /// <summary>Masked in API responses: XXXX1234.</summary>
    public string BeneficiaryAccountNumber { get; set; } = string.Empty;
    public string BeneficiaryIfsc { get; set; } = string.Empty;

    // ── Failure ───────────────────────────────────────────────────────────────
    public string? FailureReason { get; set; }

    // ── Retry ─────────────────────────────────────────────────────────────────
    /// <summary>Number of retry attempts made.</summary>
    public int RetryCount { get; set; }

    /// <summary>Maximum allowed retries (configurable, default 3).</summary>
    public int MaxRetries { get; set; } = 3;

    /// <summary>When the last retry was attempted.</summary>
    public DateTimeOffset? LastRetryAt { get; set; }

    /// <summary>Admin user who initiated the retry.</summary>
    public Guid? LastRetryBy { get; set; }

    /// <summary>Admin-provided reason for retry.</summary>
    public string? RetryReason { get; set; }

    // ── Timestamps ────────────────────────────────────────────────────────────
    public DateTime InitiatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }

    /// <summary>Admin user ID who triggered disbursement.</summary>
    public string InitiatedBy { get; set; } = string.Empty;

    // ── Domain Methods ────────────────────────────────────────────────────────

    /// <summary>Transitions Initiated → Processing after transfer submitted to Razorpay.</summary>
    public void MarkAsProcessing(string razorpayTransferId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(razorpayTransferId);

        if (Status != DisbursementStatus.Initiated)
            throw new InvalidOperationException(
                $"Cannot mark disbursement as Processing from status '{Status}'.");

        Status = DisbursementStatus.Processing;
        RazorpayTransferId = razorpayTransferId;
    }

    /// <summary>Transitions Processing → Completed after bank confirms credit.</summary>
    public void MarkAsCompleted(string utrNumber, DateTime completedAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(utrNumber);

        if (Status != DisbursementStatus.Processing)
            throw new InvalidOperationException(
                $"Cannot complete disbursement from status '{Status}'.");

        Status = DisbursementStatus.Completed;
        UtrNumber = utrNumber;
        CompletedAt = completedAt;
    }

    /// <summary>Transitions Initiated/Processing → Failed.</summary>
    public void MarkAsFailed(string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        if (Status != DisbursementStatus.Initiated && Status != DisbursementStatus.Processing)
            throw new InvalidOperationException(
                $"Cannot fail disbursement from status '{Status}'.");

        Status = DisbursementStatus.Failed;
        FailureReason = reason;
    }

    /// <summary>Transitions Completed → Reversed (rare — bank reversal).</summary>
    public void Reverse(string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        if (Status != DisbursementStatus.Completed)
            throw new InvalidOperationException(
                $"Cannot reverse disbursement from status '{Status}'.");

        Status = DisbursementStatus.Reversed;
        FailureReason = reason;
    }

    /// <summary>Returns true if the disbursement is Failed and retries remain.</summary>
    public bool CanRetry() => Status == DisbursementStatus.Failed && RetryCount < MaxRetries;

    /// <summary>
    /// Increments retry counter and resets status to Initiated for a new attempt.
    /// Only allowed when CanRetry() is true.
    /// </summary>
    public void IncrementRetry(Guid adminUserId, string reason)
    {
        if (!CanRetry())
            throw new InvalidOperationException(
                $"Cannot retry disbursement — Status: '{Status}', RetryCount: {RetryCount}/{MaxRetries}.");

        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        RetryCount++;
        LastRetryAt = DateTimeOffset.UtcNow;
        LastRetryBy = adminUserId;
        RetryReason = reason;
        Status = DisbursementStatus.Initiated;
        FailureReason = null;
    }
}
