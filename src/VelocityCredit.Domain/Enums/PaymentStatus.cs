namespace VelocityCredit.Domain.Enums;

/// <summary>Represents the lifecycle status of a payment transaction.</summary>
/// <remarks>
/// State machine (see <c>01-OVERVIEW_AND_DOMAIN.md</c> §4.5):
/// <code>
/// Initiated → Processing → Captured → PartiallyRefunded → Refunded
///                               ↓
///                            Failed
/// </code>
/// <para>
/// <c>PartiallyRefunded → Captured</c> is <strong>not</strong> allowed (refunds never reverse).
/// </para>
/// </remarks>
public enum PaymentStatus
{
    /// <summary>Order created, awaiting user checkout.</summary>
    Initiated = 0,

    /// <summary>Razorpay order submitted, awaiting capture.</summary>
    Processing = 1,

    /// <summary>Payment successfully captured.</summary>
    Captured = 2,

    /// <summary>Payment failed or expired.</summary>
    Failed = 3,

    /// <summary>Sum of processed refunds equals the captured amount.</summary>
    Refunded = 4,

    /// <summary>One or more refunds processed but their sum is strictly less than the captured amount.</summary>
    PartiallyRefunded = 5,
}
