using System.Text.Json;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Domain.ValueObjects;

namespace VelocityCredit.Application.Payments.WebhookHandlers;

/// <summary>
/// Handles <c>payment.failed</c> Razorpay webhook events. Phase 02 §10.3.
/// </summary>
/// <remarks>
/// Marks the matching <see cref="Payment"/> as <c>Failed</c> with the
/// Razorpay-provided <c>error_description</c>. Idempotent — replays against
/// an already-Failed payment short-circuit; replays against a Captured /
/// PartiallyRefunded / Refunded payment are skipped (capture wins; gateway
/// occasionally sends both events out-of-order).
/// </remarks>
public sealed class PaymentFailedHandler : IWebhookEventHandler
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<PaymentFailedHandler> _logger;

    public PaymentFailedHandler(
        IUnitOfWork unitOfWork,
        ILogger<PaymentFailedHandler> logger)
    {
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public string EventType => "payment.failed";

    public async Task<HandlerResult> HandleAsync(
        Domain.Entities.Admin.WebhookEvent record,
        RazorpayEventEnvelope envelope,
        JsonElement payload,
        CancellationToken ct)
    {
        if (payload.ValueKind != JsonValueKind.Object)
            return HandlerResult.Skipped("payment.failed payload missing 'payment' entity.");

        var razorpayOrderId = payload.TryGetProperty("order_id", out var oid) ? oid.GetString() : null;
        if (string.IsNullOrEmpty(razorpayOrderId))
            return HandlerResult.Skipped("payment.failed payload is missing order_id.");

        var payment = await _unitOfWork.Payments.GetByRazorpayOrderIdAsync(razorpayOrderId, ct);
        if (payment is null)
        {
            _logger.LogWarning(
                "Received payment.failed for unknown order {OrderId}", razorpayOrderId);
            return HandlerResult.Skipped($"Unknown Razorpay order '{razorpayOrderId}'.");
        }

        if (payment.Status == PaymentStatus.Failed)
            return HandlerResult.Skipped("Payment already failed (idempotent replay).");

        if (payment.Status == PaymentStatus.Captured
            || payment.Status == PaymentStatus.PartiallyRefunded
            || payment.Status == PaymentStatus.Refunded)
        {
            _logger.LogInformation(
                "Ignoring payment.failed against post-capture payment {PaymentId} in status {Status}",
                payment.Id, payment.Status);
            return HandlerResult.Skipped(
                $"Capture wins; payment {payment.Status} cannot be marked Failed.");
        }

        var reason = payload.TryGetProperty("error_description", out var err)
            ? err.GetString()
            : "payment_failed";

        var fromStatus = payment.Status;
        payment.MarkAsFailed(reason);

        await _unitOfWork.PaymentStatusHistory.AddAsync(
            PaymentStatusHistory.Create(
                payment.Id, fromStatus, PaymentStatus.Failed,
                "Razorpay-Webhook", $"Event {envelope.Event} (id {envelope.Id}): {reason}"),
            ct);

        await _unitOfWork.Payments.UpdateAsync(payment, payment.RowVersion, ct);

        return HandlerResult.Processed(nameof(Payment), payment.Id);
    }
}
