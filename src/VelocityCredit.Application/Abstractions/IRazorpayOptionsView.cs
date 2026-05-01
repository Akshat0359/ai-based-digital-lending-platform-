namespace VelocityCredit.Application.Abstractions;

/// <summary>
/// Read-only projection of the running Razorpay configuration that can be
/// safely returned to the Application layer without leaking the
/// Infrastructure-owned <c>RazorpayOptions</c> type. Implemented in
/// <c>VelocityCredit.Infrastructure</c> on top of
/// <c>IOptionsMonitor&lt;RazorpayOptions&gt;</c>.
/// </summary>
/// <remarks>
/// All fields here MUST be safe to surface to admin diagnostics — secrets
/// (<c>KeySecret</c>, raw <c>WebhookSecret</c>) are intentionally absent.
/// Phase 03 §23.6.
/// </remarks>
public interface IRazorpayOptionsView
{
    /// <summary>Snapshot of the current options. Cheap to call; never null.</summary>
    RazorpayOptionsSnapshot Snapshot { get; }
}

/// <summary>
/// Immutable record exposing only the safe-to-display members of the
/// Razorpay options. The webhook secret is forwarded verbatim only so a
/// caller that already has the right to see it (e.g. the diagnostics
/// handler computing a fingerprint) can compute a one-way hash; it is
/// never persisted or returned over the wire.
/// </summary>
public sealed record RazorpayOptionsSnapshot(
    string BaseUrl,
    string WebhookSecret,
    bool EnableDisbursementPollingFallback,
    bool AutoFetchSettlements,
    int WebhookIpAllowListCount,
    decimal DisbursementSafetyBufferRupees);
