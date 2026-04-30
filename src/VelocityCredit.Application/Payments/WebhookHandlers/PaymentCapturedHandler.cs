using System.Text.Json;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Domain.ValueObjects;

namespace VelocityCredit.Application.Payments.WebhookHandlers;

/// <summary>
/// Handles <c>payment.captured</c> Razorpay webhook events. Phase 02 §10.3.
/// </summary>
/// <remarks>
/// <para>
/// On a successful capture: marks the <see cref="Payment"/> Captured, copies
/// fee/tax fields, appends a <see cref="PaymentStatusHistory"/> row, marks the
/// matching <see cref="Domain.Entities.Lending.Emi"/> Paid, decrements loan
/// outstanding, and closes the loan if the EMI was the last one.
/// </para>
/// <para>
/// All transitions are idempotent: replays of the same event find the payment
/// already in a post-capture status (<c>Captured</c>, <c>PartiallyRefunded</c>,
/// <c>Refunded</c>) and short-circuit as <c>Skipped</c>. Out-of-order events
/// where the payment is in <c>Failed</c> are also skipped — capture cannot
/// resurrect a failed payment.
/// </para>
/// </remarks>
public sealed class PaymentCapturedHandler : IWebhookEventHandler
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<PaymentCapturedHandler> _logger;

    public PaymentCapturedHandler(
        IUnitOfWork unitOfWork,
        ILogger<PaymentCapturedHandler> logger)
    {
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public string EventType => "payment.captured";

    public async Task<HandlerResult> HandleAsync(
        Domain.Entities.Admin.WebhookEvent record,
        RazorpayEventEnvelope envelope,
        JsonElement payload,
        CancellationToken ct)
    {
        if (payload.ValueKind != JsonValueKind.Object)
            return HandlerResult.Skipped("payment.captured payload missing 'payment' entity.");

        var razorpayPaymentId = payload.TryGetProperty("id", out var idEl) ? idEl.GetString() : null;
        var razorpayOrderId = payload.TryGetProperty("order_id", out var oid) ? oid.GetString() : null;
        if (string.IsNullOrEmpty(razorpayPaymentId) || string.IsNullOrEmpty(razorpayOrderId))
            return HandlerResult.Skipped("payment.captured payload is missing id/order_id.");

        // Dedupe: webhook events are delivered at-least-once. If we've already
        // booked this payment id into a post-capture status, exit fast.
        var byPaymentId = await _unitOfWork.Payments
            .GetByRazorpayPaymentIdAsync(razorpayPaymentId, ct);
        if (byPaymentId is not null && IsPostCaptureTerminal(byPaymentId.Status))
        {
            _logger.LogInformation(
                "Webhook dedupe — payment {RazorpayPaymentId} already in post-capture status {Status}",
                razorpayPaymentId, byPaymentId.Status);
            return HandlerResult.Skipped(
                $"Payment already in post-capture status {byPaymentId.Status}.");
        }

        var payment = await _unitOfWork.Payments.GetByRazorpayOrderIdAsync(razorpayOrderId, ct);
        if (payment is null)
        {
            _logger.LogWarning(
                "Received payment.captured for unknown order {OrderId}", razorpayOrderId);
            return HandlerResult.Skipped($"Unknown Razorpay order '{razorpayOrderId}'.");
        }

        // Out-of-order / terminal states.
        switch (payment.Status)
        {
            case PaymentStatus.Captured:
                return HandlerResult.Skipped("Payment already captured (idempotent replay).");
            case PaymentStatus.Failed:
            case PaymentStatus.PartiallyRefunded:
            case PaymentStatus.Refunded:
                _logger.LogInformation(
                    "Ignoring out-of-order payment.captured for payment {PaymentId} in non-capturable status {Status}",
                    payment.Id, payment.Status);
                return HandlerResult.Skipped(
                    $"Out-of-order capture against {payment.Status} payment.");
        }

        var capturedAt = payload.TryGetProperty("captured_at", out var ca)
                && ca.ValueKind == JsonValueKind.Number
                && ca.TryGetInt64(out var capUnix)
            ? DateTimeOffset.FromUnixTimeSeconds(capUnix).UtcDateTime
            : DateTime.UtcNow;

        var method = payload.TryGetProperty("method", out var m) ? m.GetString() : null;
        var vpa = payload.TryGetProperty("vpa", out var v) ? v.GetString() : null;
        var bank = payload.TryGetProperty("bank", out var b) ? b.GetString() : null;
        var card = payload.TryGetProperty("card", out var cd) && cd.ValueKind == JsonValueKind.Object
                && cd.TryGetProperty("network", out var n) ? n.GetString() : null;

        var priorStatus = payment.Status;
        payment.MarkAsCaptured(
            razorpayPaymentId,
            payment.RazorpaySignature ?? "Razorpay-Webhook",
            method,
            vpa ?? bank ?? card,
            capturedAt);

        if (payload.TryGetProperty("fee", out var fee) && fee.ValueKind == JsonValueKind.Number
            && fee.TryGetInt64(out var feePaise))
            payment.GatewayFee = feePaise / 100m;

        if (payload.TryGetProperty("tax", out var tax) && tax.ValueKind == JsonValueKind.Number
            && tax.TryGetInt64(out var taxPaise))
            payment.GatewayTax = taxPaise / 100m;

        await _unitOfWork.PaymentStatusHistory.AddAsync(
            PaymentStatusHistory.Create(
                payment.Id, priorStatus, PaymentStatus.Captured,
                "Razorpay-Webhook", $"Event {envelope.Event} (id {envelope.Id})"),
            ct);

        // Mark EMI paid + update loan outstanding.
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

        return HandlerResult.Processed(nameof(Payment), payment.Id);
    }

    private static bool IsPostCaptureTerminal(PaymentStatus status) =>
        status == PaymentStatus.Captured
        || status == PaymentStatus.PartiallyRefunded
        || status == PaymentStatus.Refunded;
}
