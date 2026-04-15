namespace VelocityCredit.Domain.Enums;

/// <summary>Classifies how a single payment line item was matched during reconciliation.</summary>
public enum ReconciliationMatchStatus
{
    /// <summary>Found in both Razorpay and DB, amounts match within tolerance.</summary>
    Matched = 0,

    /// <summary>Found in both but amounts differ beyond the configured tolerance.</summary>
    AmountMismatch = 1,

    /// <summary>Present in Razorpay settlement but not in the database ("ghost payment").</summary>
    UnmatchedInRazorpay = 2,

    /// <summary>Present in the database but not in Razorpay settlement.</summary>
    MissingInRazorpay = 3,
}
