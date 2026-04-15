namespace VelocityCredit.Domain.Enums;

/// <summary>Resolution status for an individual reconciliation line item.</summary>
public enum ReconciliationResolution
{
    /// <summary>Not yet resolved — awaiting admin action.</summary>
    Pending = 0,

    /// <summary>Admin confirmed the mismatch is expected.</summary>
    ManuallyVerified = 1,

    /// <summary>Admin initiated a refund for this payment.</summary>
    RefundInitiated = 2,

    /// <summary>Admin decided to ignore this mismatch (with reason).</summary>
    Ignored = 3,

    /// <summary>Escalated to finance team / Razorpay support.</summary>
    Escalated = 4,
}
