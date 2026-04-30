namespace VelocityCredit.Infrastructure.Options;

/// <summary>
/// Razorpay-specific reconciliation sub-options bound from <c>Razorpay:Reconciliation</c>.
/// Distinct from the broader <see cref="ReconciliationOptions"/> that controls the
/// <c>ReconciliationEngine</c> match thresholds.
/// </summary>
/// <remarks>
/// Defined in <c>docs/PhasePlans/RazorpayCompletion/01-OVERVIEW_AND_DOMAIN.md</c> §2.2.
/// </remarks>
public class RazorpayReconciliationOptions
{
    /// <summary>
    /// When true, a daily background job pulls Razorpay settlements via
    /// <c>GET /v1/settlements</c>. Off in Sandbox (manual CSV), on in Live.
    /// </summary>
    public bool AutoFetchSettlements { get; set; } = false;

    /// <summary>Cron schedule for the settlement-fetch job (defaults to 04:00 UTC daily).</summary>
    public string SettlementFetchCron { get; set; } = "0 4 * * *";
}
