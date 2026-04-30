using System.Text.Json;
using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Payments.Commands;
using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Payments.Handlers;

/// <summary>
/// Processes an inbound Razorpay webhook. Verifies the HMAC-SHA256 signature,
/// deduplicates on <c>RazorpayPaymentId</c>, and advances the corresponding
/// <see cref="Payment"/> state machine. Only <c>payment.captured</c>,
/// <c>payment.authorized</c>, and <c>payment.failed</c> events are acted on —
/// all other events are acknowledged with a 200 OK but ignored.
/// </summary>
public class ProcessWebhookCommandHandler
    : IRequestHandler<ProcessWebhookCommand, Result>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IRazorpayService _razorpay;
    private readonly ILogger<ProcessWebhookCommandHandler> _logger;

    public ProcessWebhookCommandHandler(
        IUnitOfWork unitOfWork,
        IRazorpayService razorpay,
        ILogger<ProcessWebhookCommandHandler> logger)
    {
        _unitOfWork = unitOfWork;
        _razorpay = razorpay;
        _logger = logger;
    }

    public async Task<Result> Handle(
        ProcessWebhookCommand request,
        CancellationToken cancellationToken)
    {
        if (!_razorpay.VerifyWebhookSignature(request.RawBody, request.SignatureHeader))
        {
            _logger.LogWarning("Rejected Razorpay webhook with invalid signature");
            return Result.Failure("Invalid webhook signature");
        }

        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(request.RawBody);
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Razorpay webhook body was not valid JSON");
            return Result.Failure("Malformed webhook body");
        }

        using (doc)
        {
            var root = doc.RootElement;
            var eventType = root.TryGetProperty("event", out var evt) ? evt.GetString() : null;
            if (string.IsNullOrWhiteSpace(eventType))
                return Result.Success();

            _logger.LogInformation("Processing Razorpay webhook event {EventType}", eventType);

            switch (eventType)
            {
                case "payment.captured":
                    await HandlePaymentSuccessAsync(root, eventType, cancellationToken);
                    break;

                case "payment.authorized":
                    // In Razorpay, authorized != captured — funds are held but not yet
                    // moved. Capture is confirmed via payment.captured. Ack the event
                    // (200 OK) but don't transition Payment to Captured here.
                    _logger.LogInformation(
                        "Ignoring Razorpay webhook event payment.authorized — waiting for payment.captured");
                    break;

                case "payment.failed":
                    await HandlePaymentFailedAsync(root, cancellationToken);
                    break;

                default:
                    _logger.LogDebug("Ignoring Razorpay webhook event {EventType}", eventType);
                    break;
            }
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    private async Task HandlePaymentSuccessAsync(
        JsonElement root, string eventType, CancellationToken ct)
    {
        if (!TryGetPaymentEntity(root, out var entity))
            return;

        var razorpayPaymentId = entity.GetProperty("id").GetString();
        var razorpayOrderId = entity.TryGetProperty("order_id", out var oid) ? oid.GetString() : null;
        if (string.IsNullOrEmpty(razorpayPaymentId) || string.IsNullOrEmpty(razorpayOrderId))
            return;

        // Dedupe: webhook events are delivered at-least-once.
        var byPaymentId = await _unitOfWork.Payments.GetByRazorpayPaymentIdAsync(
            razorpayPaymentId, ct);
        if (byPaymentId is not null
            && (byPaymentId.Status == PaymentStatus.Captured
                || byPaymentId.Status == PaymentStatus.PartiallyRefunded
                || byPaymentId.Status == PaymentStatus.Refunded))
        {
            _logger.LogInformation(
                "Webhook dedupe — payment {RazorpayPaymentId} already in post-capture status {PaymentStatus}",
                razorpayPaymentId, byPaymentId.Status);
            return;
        }

        var payment = await _unitOfWork.Payments.GetByRazorpayOrderIdAsync(razorpayOrderId, ct);
        if (payment is null)
        {
            _logger.LogWarning(
                "Received {EventType} for unknown order {OrderId}", eventType, razorpayOrderId);
            return;
        }

        // Guard for out-of-order or terminal states: a payment that has already
        // been marked Failed, PartiallyRefunded or Refunded must not flip back to
        // Captured, and MarkAsCaptured would throw in those cases. Ack the event
        // quietly so an at-least-once duplicate does not fail the webhook attempt.
        switch (payment.Status)
        {
            case PaymentStatus.Captured:
                return;
            case PaymentStatus.Failed:
            case PaymentStatus.PartiallyRefunded:
            case PaymentStatus.Refunded:
                _logger.LogInformation(
                    "Ignoring out-of-order {EventType} for payment {PaymentId} in non-capturable status {PaymentStatus}",
                    eventType, payment.Id, payment.Status);
                return;
        }

        var capturedAt = entity.TryGetProperty("captured_at", out var ca)
                && ca.ValueKind == JsonValueKind.Number
            ? DateTimeOffset.FromUnixTimeSeconds(ca.GetInt64()).UtcDateTime
            : DateTime.UtcNow;

        var method = entity.TryGetProperty("method", out var m) ? m.GetString() : null;
        var vpa = entity.TryGetProperty("vpa", out var v) ? v.GetString() : null;
        var bank = entity.TryGetProperty("bank", out var b) ? b.GetString() : null;
        var card = entity.TryGetProperty("card", out var cd) && cd.TryGetProperty("network", out var n)
            ? n.GetString() : null;

        // Preserve any real checkout signature we already stored; otherwise mark this
        // capture as webhook-originated rather than storing a non-signature placeholder
        // (the envelope signature was already verified by VerifyWebhookSignature above).
        var priorStatus = payment.Status;
        payment.MarkAsCaptured(
            razorpayPaymentId,
            payment.RazorpaySignature ?? "Razorpay-Webhook",
            method,
            vpa ?? bank ?? card,
            capturedAt);

        if (entity.TryGetProperty("fee", out var fee) && fee.ValueKind == JsonValueKind.Number)
            payment.GatewayFee = fee.GetInt64() / 100m;
        if (entity.TryGetProperty("tax", out var tax) && tax.ValueKind == JsonValueKind.Number)
            payment.GatewayTax = tax.GetInt64() / 100m;

        await _unitOfWork.PaymentStatusHistory.AddAsync(
            PaymentStatusHistory.Create(
                payment.Id, priorStatus, PaymentStatus.Captured,
                "Razorpay-Webhook", $"Event {eventType}"),
            ct);

        // Mark EMI paid + update loan outstanding (and close the loan if this was the last EMI).
        if (payment.EmiId.HasValue)
        {
            var loan = await _unitOfWork.Loans.GetByIdWithDetailsAsync(payment.LoanId, ct);
            var emi = loan?.Emis.FirstOrDefault(e => e.Id == payment.EmiId.Value);
            if (loan is not null && emi is not null && emi.Status != EmiStatus.Paid)
            {
                emi.RecordPayment(payment.Amount, payment.PaymentNumber, capturedAt);
                if (emi.Status == EmiStatus.Paid)
                    loan.UpdateOutstandingAfterPayment(emi.PrincipalComponent, emi.InterestComponent);
            }
        }

        await _unitOfWork.Payments.UpdateAsync(payment, payment.RowVersion, ct);
    }

    private async Task HandlePaymentFailedAsync(JsonElement root, CancellationToken ct)
    {
        if (!TryGetPaymentEntity(root, out var entity))
            return;

        var razorpayOrderId = entity.TryGetProperty("order_id", out var oid) ? oid.GetString() : null;
        if (string.IsNullOrEmpty(razorpayOrderId))
            return;

        var payment = await _unitOfWork.Payments.GetByRazorpayOrderIdAsync(razorpayOrderId, ct);
        if (payment is null || payment.Status == PaymentStatus.Failed)
            return;

        var reason = entity.TryGetProperty("error_description", out var err)
            ? err.GetString()
            : "payment_failed";

        var fromStatus = payment.Status;
        payment.MarkAsFailed(reason);

        await _unitOfWork.PaymentStatusHistory.AddAsync(
            PaymentStatusHistory.Create(
                payment.Id, fromStatus, PaymentStatus.Failed,
                "Razorpay-Webhook", reason),
            ct);

        await _unitOfWork.Payments.UpdateAsync(payment, payment.RowVersion, ct);
    }

    private static bool TryGetPaymentEntity(JsonElement root, out JsonElement entity)
    {
        entity = default;
        if (!root.TryGetProperty("payload", out var payload))
            return false;
        if (!payload.TryGetProperty("payment", out var payment))
            return false;
        if (!payment.TryGetProperty("entity", out var e))
            return false;

        entity = e;
        return true;
    }
}
