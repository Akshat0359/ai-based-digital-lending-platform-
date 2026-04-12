namespace VelocityCredit.Domain.Enums;

/// <summary>Indicates the reconciliation state of a captured payment.</summary>
public enum ReconciliationStatus
{
    /// <summary>Not yet reconciled.</summary>
    Pending = 0,

    /// <summary>Payment matches Razorpay settlement.</summary>
    Matched = 1,

    /// <summary>Mismatch detected.</summary>
    Unmatched = 2,

    /// <summary>Admin verified manually.</summary>
    ManuallyVerified = 3,
}
