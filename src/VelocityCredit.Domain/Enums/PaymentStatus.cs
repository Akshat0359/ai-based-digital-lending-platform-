namespace VelocityCredit.Domain.Enums;

/// <summary>Represents the lifecycle status of a payment transaction.</summary>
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

    /// <summary>Full or partial refund processed.</summary>
    Refunded = 4,
}
