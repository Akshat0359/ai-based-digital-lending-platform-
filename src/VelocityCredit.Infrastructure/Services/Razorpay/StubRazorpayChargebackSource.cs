using Microsoft.Extensions.Logging;
using VelocityCredit.Infrastructure.Services;

namespace VelocityCredit.Infrastructure.Services.Razorpay;

/// <summary>
/// Stub <see cref="IRazorpayChargebackSource"/> — Phase 04 §28. Returns an
/// empty list so the disputes reconciliation lane runs deterministically in
/// every environment until a real Razorpay <c>GET /v1/settlements/adjustments</c>
/// integration replaces it. Open/Lost disputes in the database will be reported
/// as <c>MissingInRazorpay</c> until then, which is the correct behaviour for
/// a stub-backed engine.
/// </summary>
internal sealed class StubRazorpayChargebackSource : IRazorpayChargebackSource
{
    private readonly ILogger<StubRazorpayChargebackSource> _logger;

    public StubRazorpayChargebackSource(ILogger<StubRazorpayChargebackSource> logger)
    {
        _logger = logger;
    }

    public Task<IReadOnlyList<DisputesReconciliation.ChargebackAdjustment>> GetChargebacksAsync(
        DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        _logger.LogDebug(
            "StubRazorpayChargebackSource: returning 0 chargebacks for period {From}..{To} " +
            "(replace with real Razorpay /v1/settlements/adjustments integration for production).",
            from, to);
        return Task.FromResult<IReadOnlyList<DisputesReconciliation.ChargebackAdjustment>>(
            Array.Empty<DisputesReconciliation.ChargebackAdjustment>());
    }
}
