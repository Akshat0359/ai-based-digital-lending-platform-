using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Infrastructure.Options;

/// <summary>
/// Configuration contract for the Razorpay integration. The <see cref="Mode"/>
/// property is the single switch that drives every behavioural difference between
/// in-process tests, Razorpay's test plane, and live production.
/// </summary>
/// <remarks>
/// Defined in <c>docs/PhasePlans/RazorpayCompletion/01-OVERVIEW_AND_DOMAIN.md</c> §2 and §4.4.
/// Boot-time validation is added in Phase 02 (<see cref="RazorpayMode"/>-aware <c>IValidateOptions</c>).
/// </remarks>
public class RazorpayOptions
{
    public const string SectionName = "Razorpay";

    /// <summary>
    /// Operating mode (Mock | Sandbox | Live). The single switch that drives every
    /// difference between offline tests, sandbox/test plane, and production.
    /// </summary>
    public RazorpayMode Mode { get; set; } = RazorpayMode.Sandbox;

    public string KeyId { get; set; } = string.Empty;
    public string KeySecret { get; set; } = string.Empty;
    public string WebhookSecret { get; set; } = string.Empty;

    /// <summary>
    /// Razorpay API base URL. When left at the default it points at the public
    /// Razorpay endpoint shared by Sandbox and Live (mode is a function of the keys,
    /// not the host). Boot-time validation in Phase 02 enforces HTTPS.
    /// </summary>
    public string BaseUrl { get; set; } = "https://api.razorpay.com/v1/";

    /// <summary>
    /// Razorpay Subscriptions plan ID used when setting up an auto-debit
    /// mandate (see <c>SetupAutoDebitCommandHandler</c>). Configure via
    /// <c>Razorpay:DefaultSubscriptionPlanId</c>. When empty, auto-debit
    /// setup will fail with a descriptive error.
    /// </summary>
    public string DefaultSubscriptionPlanId { get; set; } = string.Empty;

    /// <summary>
    /// Razorpay-published webhook source IPs (and optional CIDRs) that the inbound
    /// webhook controller will accept. Empty in Sandbox is permitted; in Live mode
    /// startup fails fast unless this list is non-empty.
    /// </summary>
    public string[] WebhookIpAllowList { get; set; } = Array.Empty<string>();

    /// <summary>
    /// When true, the <c>DisbursementPollingJob</c> runs as a fallback polling loop.
    /// The default is <c>true</c> so that Sandbox / CI environments without a webhook
    /// tunnel still see disbursement state converge. Live deployments should explicitly
    /// set this to <c>false</c> in their configuration once webhooks are wired (the
    /// webhook is the source of truth — see gap §6.16). Phase-02 introduces an
    /// <c>IPostConfigureOptions&lt;RazorpayOptions&gt;</c> that auto-flips this to
    /// <c>false</c> when <see cref="Mode"/> is <see cref="RazorpayMode.Live"/>.
    /// </summary>
    public bool EnableDisbursementPollingFallback { get; set; } = true;

    /// <summary>
    /// Phase 02 §16.2 — minimum buffer (in rupees) to retain in the merchant
    /// balance after a disbursement attempt. The pre-disbursement balance check
    /// in <see cref="VelocityCredit.Application.Payments.Handlers.InitiateDisbursementCommandHandler"/>
    /// rejects a transfer when <c>balance &lt; loan.DisbursedAmount + this buffer</c>.
    /// Default ₹10,000 keeps overhead for fees and concurrent transfers.
    /// </summary>
    public decimal DisbursementSafetyBufferRupees { get; set; } = 10_000m;

    /// <summary>Razorpay-specific reconciliation sub-options.</summary>
    public RazorpayReconciliationOptions Reconciliation { get; set; } = new();

    /// <summary>
    /// Phase 04 §27.2 — maximum size of an inbound webhook body in bytes
    /// (default 64 KB). Requests exceeding this cap are rejected with
    /// <c>413 Payload Too Large</c> by the webhook endpoint *before* HMAC
    /// verification, providing the body-tampering DoS mitigation called out
    /// in §27.2. Must be ≥ 1 KB.
    /// </summary>
    public int MaxWebhookBodyBytes { get; set; } = 64 * 1024;

    /// <summary>
    /// Phase 04 §27.4 — refund amount (in rupees) above which dual-approval
    /// (4-eyes) is required. The refund command rejects any request above
    /// this threshold that does not carry a distinct
    /// <c>SecondaryApproverId</c> alongside the initiating admin. Default
    /// ₹50,000 matches the policy in §27.4.
    /// </summary>
    public decimal RefundDualApprovalThresholdRupees { get; set; } = 50_000m;

    /// <summary>
    /// Phase 04 §30.4 — duration in seconds for which the
    /// <c>RazorpayHealthCheck</c> caches its last result (Healthy / Degraded /
    /// Unhealthy). Set to 0 to disable caching. Default 30 s prevents
    /// hammering Razorpay on every readiness probe.
    /// </summary>
    public int HealthCheckCacheSeconds { get; set; } = 30;
}
