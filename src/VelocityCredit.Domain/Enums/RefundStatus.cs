namespace VelocityCredit.Domain.Enums;

/// <summary>
/// Lifecycle status of a <see cref="VelocityCredit.Domain.Entities.Payments.Refund"/> request.
/// </summary>
/// <remarks>
/// State machine (see <c>01-OVERVIEW_AND_DOMAIN.md</c> §6.2):
/// <code>
/// Initiated → Pending → Processed
///     │           │
///     └───────────┴──→ Failed
/// </code>
/// </remarks>
public enum RefundStatus
{
    /// <summary>Admin clicked Refund; request not yet sent to Razorpay.</summary>
    Initiated = 0,

    /// <summary>Razorpay has accepted the request and is processing it.</summary>
    Pending = 1,

    /// <summary>Razorpay has confirmed the refund (<c>refund.processed</c> webhook).</summary>
    Processed = 2,

    /// <summary>Razorpay rejected or failed the refund.</summary>
    Failed = 3,
}
