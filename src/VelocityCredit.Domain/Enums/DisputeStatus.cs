namespace VelocityCredit.Domain.Enums;

/// <summary>
/// Lifecycle status of a <see cref="VelocityCredit.Domain.Entities.Payments.Dispute"/>
/// (a customer-initiated chargeback).
/// </summary>
/// <remarks>
/// State machine (see <c>01-OVERVIEW_AND_DOMAIN.md</c> §6.3):
/// <code>
/// Open → UnderReview → Won
///                    → Lost
///    └──────────────→ Closed   (no evidence required, e.g. fraud chargeback closed by issuer)
/// </code>
/// </remarks>
public enum DisputeStatus
{
    /// <summary>Dispute has been raised by the issuer and we have not yet responded.</summary>
    Open = 0,

    /// <summary>Evidence submitted; awaiting Razorpay/network adjudication.</summary>
    UnderReview = 1,

    /// <summary>Adjudicated in our favour (funds returned).</summary>
    Won = 2,

    /// <summary>Adjudicated against us (funds permanently debited).</summary>
    Lost = 3,

    /// <summary>Closed without adjudication (e.g. issuer withdrew, or fraud chargeback closed).</summary>
    Closed = 4,
}
