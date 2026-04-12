namespace VelocityCredit.Domain.Enums;

/// <summary>Represents the lifecycle status of a disbursement transfer.</summary>
public enum DisbursementStatus
{
    /// <summary>Admin triggered disbursement.</summary>
    Initiated = 0,

    /// <summary>Transfer submitted to Razorpay Routes.</summary>
    Processing = 1,

    /// <summary>Bank confirmed credit (UTR received).</summary>
    Completed = 2,

    /// <summary>Transfer failed.</summary>
    Failed = 3,

    /// <summary>Bank reversed the credit (rare).</summary>
    Reversed = 4,
}
