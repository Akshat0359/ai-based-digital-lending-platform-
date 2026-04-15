using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Contracts.Admin;

/// <summary>
/// Request to reconcile a single payment with the Razorpay gateway.
/// </summary>
public record ReconcilePaymentRequest
{
    /// <summary>Razorpay payment identifier to match against.</summary>
    public string? RazorpayPaymentId { get; init; }

    /// <summary>Optional notes about the reconciliation.</summary>
    public string? Notes { get; init; }
}

/// <summary>
/// Result of reconciling a single payment.
/// </summary>
public record PaymentReconciliationResultDto
{
    /// <summary>Internal payment identifier.</summary>
    public Guid PaymentId { get; init; }

    /// <summary>Match status after reconciliation.</summary>
    public ReconciliationMatchStatus MatchStatus { get; init; }

    /// <summary>Amount difference between internal and gateway records, if any.</summary>
    public decimal? AmountDifference { get; init; }

    /// <summary>Whether the payment is now reconciled.</summary>
    public bool IsReconciled { get; init; }
}

/// <summary>
/// Result of retrying a failed disbursement.
/// </summary>
public record DisbursementRetryResultDto
{
    /// <summary>Disbursement identifier.</summary>
    public Guid DisbursementId { get; init; }

    /// <summary>Current status after the retry attempt.</summary>
    public string Status { get; init; } = null!;

    /// <summary>Current retry attempt number.</summary>
    public int RetryAttempt { get; init; }

    /// <summary>Maximum number of retries allowed.</summary>
    public int MaxRetries { get; init; }
}

/// <summary>
/// Result of retrying a failed notification.
/// </summary>
public record NotificationRetryResultDto
{
    /// <summary>Notification identifier.</summary>
    public Guid NotificationId { get; init; }

    /// <summary>Current status after the retry attempt.</summary>
    public string Status { get; init; } = null!;

    /// <summary>Current retry attempt number.</summary>
    public int RetryAttempt { get; init; }

    /// <summary>Maximum number of retries allowed.</summary>
    public int MaxRetries { get; init; }
}
