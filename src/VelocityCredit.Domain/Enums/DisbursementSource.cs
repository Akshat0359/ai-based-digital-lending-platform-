namespace VelocityCredit.Domain.Enums;

/// <summary>
/// Identifies how a <see cref="VelocityCredit.Domain.Entities.Payments.DisbursementTransfer"/>
/// last had its status synced. Distinguishes the webhook-driven path (the source of truth in
/// production) from the polling fallback (used in CI when no webhook tunnel is available).
/// </summary>
/// <remarks>
/// Defined in <c>01-OVERVIEW_AND_DOMAIN.md</c> §4.2 (closes gap §6.16).
/// </remarks>
public enum DisbursementSource
{
    /// <summary>The status was last updated by Razorpay's <c>transfer.*</c> webhook.</summary>
    Webhook = 0,

    /// <summary>The status was last updated by the polling fallback job.</summary>
    Polling = 1,
}
