using VelocityCredit.Application.Common;

namespace VelocityCredit.Application.Abstractions;

/// <summary>
/// Single entry point for inbound Razorpay webhooks. Verifies signature,
/// persists the raw event for the audit log, dispatches to the appropriate
/// <see cref="IWebhookEventHandler"/>, and records the outcome.
/// Defined in Phase 02 §10.1.
/// </summary>
/// <remarks>
/// <para>
/// The dispatcher always commits the <c>WebhookEvent</c> audit row before
/// returning, even on handler failure. This guarantees the admin Webhook Inbox
/// reflects every delivery attempt.
/// </para>
/// <para>
/// Returns <see cref="Result.Success"/> for any verified envelope (so Razorpay
/// stops re-delivering — admins can retry from the inbox). Returns
/// <see cref="Result.Failure"/> only for signature/IP-allow-list/malformed-body
/// failures, which the controller surfaces as a 400 / 403.
/// </para>
/// </remarks>
public interface IWebhookDispatcher
{
    /// <summary>
    /// Verifies and dispatches an inbound webhook. <paramref name="sourceIp"/>
    /// is checked against <c>RazorpayOptions.WebhookIpAllowList</c> in Live mode.
    /// </summary>
    Task<Result> DispatchAsync(
        string rawBody,
        string signatureHeader,
        string? sourceIp,
        CancellationToken ct);

    /// <summary>
    /// Re-runs the registered handler for a previously-failed
    /// <see cref="VelocityCredit.Domain.Entities.Admin.WebhookEvent"/> row.
    /// Reuses the persisted raw body — does not re-verify the signature
    /// (the row was only persisted once HMAC succeeded). Phase 02 §10.5.
    /// </summary>
    /// <returns>
    /// <see cref="Result.Success"/> if the row reached
    /// <see cref="VelocityCredit.Domain.Enums.WebhookEventStatus.Processed"/>
    /// or <see cref="VelocityCredit.Domain.Enums.WebhookEventStatus.Skipped"/>;
    /// <see cref="Result.Failure"/> if the handler raised again (the row is
    /// re-marked Failed with the new exception).
    /// </returns>
    Task<Result> RetryAsync(Guid webhookEventId, CancellationToken ct);
}
