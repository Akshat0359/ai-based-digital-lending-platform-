namespace VelocityCredit.Domain.Enums;

/// <summary>Classifies the purpose of a payment transaction.</summary>
public enum PaymentType
{
    /// <summary>Regular EMI payment.</summary>
    EmiPayment = 0,

    /// <summary>Early loan closure payment.</summary>
    Foreclosure = 1,

    /// <summary>Outbound transfer to borrower.</summary>
    Disbursement = 2,

    /// <summary>Refund to borrower.</summary>
    Refund = 3,

    /// <summary>
    /// Auto-debited EMI collected via Razorpay Subscriptions <c>subscription.charged</c>
    /// webhook. Distinguishes recurring-charge payments from one-time EMI payments
    /// so the admin Reconciliation screen and analytics can lane them separately.
    /// </summary>
    AutoDebit = 4,
}
