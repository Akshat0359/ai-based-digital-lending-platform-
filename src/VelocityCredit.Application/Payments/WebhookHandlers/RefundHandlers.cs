using System.Text.Json;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Domain.ValueObjects;

namespace VelocityCredit.Application.Payments.WebhookHandlers;

internal static class RefundEnvelopeHelpers
{
    public static (string? id, string? paymentId, long amountPaise, string? speed, DateTime ts, string? failureReason)
        Parse(JsonElement payload)
    {
        if (payload.ValueKind != JsonValueKind.Object)
            return (null, null, 0, null, DateTime.UtcNow, null);

        var id = payload.TryGetProperty("id", out var idEl) ? idEl.GetString() : null;
        var paymentId = payload.TryGetProperty("payment_id", out var pid) ? pid.GetString() : null;
        var amount = payload.TryGetProperty("amount", out var amt)
            && amt.ValueKind == JsonValueKind.Number && amt.TryGetInt64(out var paise) ? paise : 0L;
        var speed = payload.TryGetProperty("speed_processed", out var sp) ? sp.GetString()
                  : payload.TryGetProperty("speed_requested", out var sp2) ? sp2.GetString()
                  : null;
        var ts = payload.TryGetProperty("processed_at", out var pa) && pa.ValueKind == JsonValueKind.Number
            && pa.TryGetInt64(out var pUnix)
                ? DateTimeOffset.FromUnixTimeSeconds(pUnix).UtcDateTime
                : payload.TryGetProperty("created_at", out var ca) && ca.ValueKind == JsonValueKind.Number
                  && ca.TryGetInt64(out var cUnix)
                    ? DateTimeOffset.FromUnixTimeSeconds(cUnix).UtcDateTime
                    : DateTime.UtcNow;
        string? failure = null;
        if (payload.TryGetProperty("error", out var err) && err.ValueKind == JsonValueKind.Object
            && err.TryGetProperty("description", out var d))
            failure = d.GetString();
        if (string.IsNullOrEmpty(failure)
            && payload.TryGetProperty("notes", out var notes)
            && notes.ValueKind == JsonValueKind.Object
            && notes.TryGetProperty("failure_reason", out var fn))
            failure = fn.GetString();

        return (id, paymentId, amount, speed, ts, failure);
    }
}

/// <summary>
/// Phase 02 §13.1 — <c>refund.created</c>. Razorpay accepted the refund request.
/// For admin-initiated refunds the row already exists in <c>Pending</c> status
/// (set by <see cref="Handlers.InitiateRefundCommandHandler"/>); for
/// Razorpay-side auto-refunds (rare — late-failure auto-refunds) we materialise
/// the row here.
/// </summary>
public sealed class RefundCreatedHandler : IWebhookEventHandler
{
    private readonly IUnitOfWork _uow;
    private readonly ILogger<RefundCreatedHandler> _logger;

    public RefundCreatedHandler(IUnitOfWork uow, ILogger<RefundCreatedHandler> logger)
    {
        _uow = uow; _logger = logger;
    }

    public string EventType => "refund.created";

    public async Task<HandlerResult> HandleAsync(
        WebhookEvent record, RazorpayEventEnvelope envelope, JsonElement payload, CancellationToken ct)
    {
        var (id, paymentId, amountPaise, _, ts, _) = RefundEnvelopeHelpers.Parse(payload);
        if (string.IsNullOrEmpty(id))
            return HandlerResult.Skipped("refund.created payload is missing refund id.");

        var existing = await _uow.Refunds.GetByRazorpayRefundIdAsync(id, ct);
        if (existing is not null)
        {
            // Idempotent: already at Pending or beyond.
            if (existing.Status is RefundStatus.Pending or RefundStatus.Processed or RefundStatus.Failed)
                return HandlerResult.Skipped(
                    $"Refund already {existing.Status} (idempotent replay).");

            var rv = existing.RowVersion;
            existing.MarkPending(id);
            await _uow.Refunds.UpdateAsync(existing, rv, ct);
            return HandlerResult.Processed(nameof(Refund), existing.Id);
        }

        // Razorpay-side auto-refund: locate the parent payment by RazorpayPaymentId
        // and create a fresh Refund row at Pending.
        if (string.IsNullOrEmpty(paymentId))
            return HandlerResult.Skipped("refund.created auto-refund missing payment_id.");

        var payment = await _uow.Payments.GetByRazorpayPaymentIdAsync(paymentId, ct);
        if (payment is null)
        {
            _logger.LogWarning(
                "refund.created for unknown payment {RazorpayPaymentId}", paymentId);
            return HandlerResult.Skipped($"Unknown Razorpay payment '{paymentId}'.");
        }

        var amount = amountPaise > 0 ? amountPaise / 100m : payment.Amount;

        Refund created;
        try
        {
            created = payment.CreateRefund(
                amount, "Razorpay auto-refund", Guid.Empty, ts);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentOutOfRangeException)
        {
            _logger.LogWarning(ex,
                "refund.created could not materialise auto-refund for payment {PaymentId}", payment.Id);
            return HandlerResult.Skipped(ex.Message);
        }

        created.MarkPending(id);
        await _uow.Refunds.AddAsync(created, ct);
        await _uow.Payments.UpdateAsync(payment, payment.RowVersion, ct);
        return HandlerResult.Processed(nameof(Refund), created.Id);
    }
}

/// <summary>
/// Phase 02 §13.2 — <c>refund.processed</c>. Refund settled; updates the parent
/// payment's status (PartiallyRefunded / Refunded), and on full refund of an
/// EMI payment reverses the EMI back to Due.
/// </summary>
public sealed class RefundProcessedHandler : IWebhookEventHandler
{
    private readonly IUnitOfWork _uow;
    private readonly ILogger<RefundProcessedHandler> _logger;

    public RefundProcessedHandler(IUnitOfWork uow, ILogger<RefundProcessedHandler> logger)
    {
        _uow = uow; _logger = logger;
    }

    public string EventType => "refund.processed";

    public async Task<HandlerResult> HandleAsync(
        WebhookEvent record, RazorpayEventEnvelope envelope, JsonElement payload, CancellationToken ct)
    {
        var (id, _, _, _, ts, _) = RefundEnvelopeHelpers.Parse(payload);
        if (string.IsNullOrEmpty(id))
            return HandlerResult.Skipped("refund.processed payload is missing refund id.");

        string? arn = null;
        if (payload.TryGetProperty("acquirer_data", out var acq)
            && acq.ValueKind == JsonValueKind.Object
            && acq.TryGetProperty("arn", out var arnEl))
            arn = arnEl.GetString();

        var refund = await _uow.Refunds.GetByRazorpayRefundIdAsync(id, ct);
        if (refund is null)
        {
            _logger.LogWarning("refund.processed for unknown Razorpay refund {RefundId}", id);
            return HandlerResult.Skipped($"Unknown Razorpay refund '{id}'.");
        }

        if (refund.Status == RefundStatus.Processed)
            return HandlerResult.Skipped("Refund already Processed (idempotent replay).");
        if (refund.Status == RefundStatus.Failed)
            return HandlerResult.Skipped("Cannot process a Failed refund.");

        var rv = refund.RowVersion;
        refund.MarkProcessed(id, ts, arn);

        // Update parent payment's aggregate state.
        var payment = await _uow.Payments.GetByIdAsync(refund.PaymentId, ct);
        if (payment is not null)
        {
            payment.RegisterRefund(refund);

            // §13.4 — on full refund of an EMI / AutoDebit payment, reverse the
            // EMI back to Due so the next billing cycle re-collects.
            if (payment.Status == PaymentStatus.Refunded
                && payment.EmiId.HasValue
                && payment.PaymentType is PaymentType.EmiPayment or PaymentType.AutoDebit)
            {
                var loan = await _uow.Loans.GetByIdWithDetailsAsync(payment.LoanId, ct);
                var emi = loan?.Emis.FirstOrDefault(e => e.Id == payment.EmiId.Value);
                if (emi is not null && emi.Status == EmiStatus.Paid)
                {
                    emi.Status = EmiStatus.Due;
                    emi.PaidAmount = 0m;
                    emi.PaidAt = null;
                    emi.PaymentReferenceId = null;
                    if (loan is not null)
                    {
                        loan.OutstandingPrincipal += emi.PrincipalComponent;
                        loan.OutstandingAmount += emi.TotalAmount;
                        loan.PaidEmiCount = Math.Max(0, loan.PaidEmiCount - 1);
                        if (loan.Status == LoanStatus.Closed)
                        {
                            // Best-effort revert: if the loan was closed solely due
                            // to this EMI's payment, we cannot cleanly transition
                            // Closed → Active, so flag for admin via a log warning.
                            _logger.LogWarning(
                                "Refund {RefundId} reverses EMI on closed loan {LoanId} — admin reconciliation required",
                                refund.Id, loan.Id);
                        }
                    }
                }
            }

            await _uow.Payments.UpdateAsync(payment, payment.RowVersion, ct);
        }

        await _uow.Refunds.UpdateAsync(refund, rv, ct);
        return HandlerResult.Processed(nameof(Refund), refund.Id);
    }
}

/// <summary>Phase 02 §13.3 — <c>refund.failed</c>.</summary>
public sealed class RefundFailedHandler : IWebhookEventHandler
{
    private readonly IUnitOfWork _uow;
    private readonly ILogger<RefundFailedHandler> _logger;

    public RefundFailedHandler(IUnitOfWork uow, ILogger<RefundFailedHandler> logger)
    {
        _uow = uow; _logger = logger;
    }

    public string EventType => "refund.failed";

    public async Task<HandlerResult> HandleAsync(
        WebhookEvent record, RazorpayEventEnvelope envelope, JsonElement payload, CancellationToken ct)
    {
        var (id, _, _, _, _, failure) = RefundEnvelopeHelpers.Parse(payload);
        if (string.IsNullOrEmpty(id))
            return HandlerResult.Skipped("refund.failed payload is missing refund id.");

        var refund = await _uow.Refunds.GetByRazorpayRefundIdAsync(id, ct);
        if (refund is null)
        {
            _logger.LogWarning("refund.failed for unknown Razorpay refund {RefundId}", id);
            return HandlerResult.Skipped($"Unknown Razorpay refund '{id}'.");
        }

        if (refund.Status == RefundStatus.Failed)
            return HandlerResult.Skipped("Refund already Failed (idempotent replay).");
        if (refund.Status == RefundStatus.Processed)
            return HandlerResult.Skipped("Cannot fail an already-processed refund.");

        var rv = refund.RowVersion;
        refund.MarkFailed(string.IsNullOrWhiteSpace(failure) ? "Razorpay refund failed" : failure!);
        await _uow.Refunds.UpdateAsync(refund, rv, ct);
        return HandlerResult.Processed(nameof(Refund), refund.Id);
    }
}
