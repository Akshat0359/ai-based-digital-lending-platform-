using System.Text.Json;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Domain.ValueObjects;

namespace VelocityCredit.Application.Payments.WebhookHandlers;

/// <summary>
/// Handles <c>payment.authorized</c> Razorpay webhook events. Phase 02 §10.3.
/// </summary>
/// <remarks>
/// Razorpay's <c>authorized</c> state means funds are held but not yet
/// captured (auto-capture is on for our orders, so we wait for
/// <c>payment.captured</c>). This handler is intentionally a no-op aside from
/// audit logging — every authorized event is acknowledged with status
/// <c>Processed</c> so the admin Webhook Inbox sees it was handled correctly.
/// </remarks>
public sealed class PaymentAuthorizedHandler : IWebhookEventHandler
{
    private readonly ILogger<PaymentAuthorizedHandler> _logger;

    public PaymentAuthorizedHandler(ILogger<PaymentAuthorizedHandler> logger)
    {
        _logger = logger;
    }

    public string EventType => "payment.authorized";

    public Task<HandlerResult> HandleAsync(
        Domain.Entities.Admin.WebhookEvent record,
        RazorpayEventEnvelope envelope,
        JsonElement payload,
        CancellationToken ct)
    {
        var orderId = payload.ValueKind == JsonValueKind.Object
            && payload.TryGetProperty("order_id", out var oid)
            ? oid.GetString() : null;

        _logger.LogInformation(
            "Acknowledged Razorpay payment.authorized for order {OrderId} — waiting for payment.captured",
            orderId ?? "<missing>");

        // Mark as Processed so it shows green in the inbox; no domain mutations.
        return Task.FromResult(HandlerResult.Processed());
    }
}
