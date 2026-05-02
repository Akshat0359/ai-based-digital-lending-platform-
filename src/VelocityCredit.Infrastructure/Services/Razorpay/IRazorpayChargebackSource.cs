namespace VelocityCredit.Infrastructure.Services.Razorpay;

using VelocityCredit.Infrastructure.Services;

/// <summary>
/// Phase 04 §28 — Source of Razorpay chargeback adjustment rows for the
/// disputes reconciliation lane. Kept Infrastructure-private because the row
/// shape (<see cref="DisputesReconciliation.ChargebackAdjustment"/>) is also
/// Infrastructure-private.
/// <para>
/// The default implementation is a stub that returns an empty list — the
/// lane therefore reports any open/lost <c>Dispute</c> aggregates as
/// <c>MissingInRazorpay</c> until a real Razorpay Settlements / Adjustments
/// integration replaces the stub. This is by design: a stub-driven engine
/// must not silently report <em>everything</em> as matched.
/// </para>
/// </summary>
public interface IRazorpayChargebackSource
{
    /// <summary>
    /// Returns chargeback adjustments raised by Razorpay between
    /// <paramref name="from"/> and <paramref name="to"/> (inclusive UTC).
    /// </summary>
    Task<IReadOnlyList<DisputesReconciliation.ChargebackAdjustment>> GetChargebacksAsync(
        DateOnly from, DateOnly to, CancellationToken ct = default);
}
