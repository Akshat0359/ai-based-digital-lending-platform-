using VelocityCredit.Domain.Entities.Payments;

namespace VelocityCredit.Application.Abstractions;

/// <summary>
/// Resolves a Razorpay <c>subscription.charged</c> envelope to a <see cref="Payment"/>
/// row. Phase 02 §11.2.
/// </summary>
/// <remarks>
/// Subscription charges arrive without an <c>order_id</c>, so the standard
/// payment-by-order lookup used by the one-time-payment flow does not apply.
/// This resolver materialises (or returns the existing, on idempotent replay)
/// <see cref="Payment"/> using the mandate's <c>RazorpaySubscriptionId</c> and
/// the next due EMI on the mandate's loan.
/// </remarks>
public interface IRecurringChargePaymentResolver
{
    /// <summary>
    /// Resolves or creates the payment for a recurring-charge event.
    /// </summary>
    /// <param name="razorpaySubscriptionId">From the envelope's subscription entity.</param>
    /// <param name="razorpayPaymentId">From the envelope's nested payment entity.</param>
    /// <param name="amountInPaise">Charged amount in paise.</param>
    /// <param name="chargedAt">When the charge was recorded by Razorpay (UTC).</param>
    /// <param name="paymentMethod">Optional payment-method label from the payload.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// A non-null <see cref="RecurringChargeResolution"/> on success. The
    /// dispatcher uses <see cref="RecurringChargeResolution.AlreadyExisted"/>
    /// to short-circuit duplicate webhook deliveries.
    /// </returns>
    /// <exception cref="RecurringChargeForUnknownMandateException">
    /// Mandate is missing or not in <c>Active</c> status.
    /// </exception>
    Task<RecurringChargeResolution> ResolveAsync(
        string razorpaySubscriptionId,
        string razorpayPaymentId,
        long amountInPaise,
        DateTime chargedAt,
        string? paymentMethod,
        CancellationToken ct);
}

/// <summary>
/// Outcome of <see cref="IRecurringChargePaymentResolver.ResolveAsync"/>.
/// </summary>
/// <param name="Payment">The created or pre-existing payment row.</param>
/// <param name="AlreadyExisted">
/// <c>true</c> if an idempotent replay was detected (no domain side-effects
/// beyond the lookup were applied); <c>false</c> for a freshly-created charge.
/// </param>
public sealed record RecurringChargeResolution(Payment Payment, bool AlreadyExisted);

/// <summary>
/// Thrown when a <c>subscription.charged</c> arrives for a subscription that
/// either does not map to any known mandate or whose mandate is in a status
/// that does not legitimately permit a charge. The dispatcher surfaces this
/// as a <c>Failed</c> webhook event for admin review.
/// </summary>
public sealed class RecurringChargeForUnknownMandateException : InvalidOperationException
{
    public RecurringChargeForUnknownMandateException(string message) : base(message) { }
}
