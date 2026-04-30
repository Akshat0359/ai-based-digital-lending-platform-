using System.Text.Json;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Domain.Common;
using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Domain.ValueObjects;

namespace VelocityCredit.Application.Payments.WebhookHandlers;

internal static class DisputeEnvelopeHelpers
{
    public static (string? id, string? paymentId, long amountPaise, string? currency,
        string? reason, string? resolution, DateTime ts, DateTime? respondBy)
        Parse(JsonElement payload)
    {
        if (payload.ValueKind != JsonValueKind.Object)
            return (null, null, 0, null, null, null, DateTime.UtcNow, null);

        var id = payload.TryGetProperty("id", out var idEl) ? idEl.GetString() : null;
        var paymentId = payload.TryGetProperty("payment_id", out var pid) ? pid.GetString() : null;
        var amount = payload.TryGetProperty("amount", out var amt)
            && amt.ValueKind == JsonValueKind.Number && amt.TryGetInt64(out var paise) ? paise : 0L;
        var currency = payload.TryGetProperty("currency", out var c) ? c.GetString() : null;
        var reason = payload.TryGetProperty("reason_code", out var r) ? r.GetString()
                  : payload.TryGetProperty("reason_description", out var rd) ? rd.GetString()
                  : null;
        var resolution = payload.TryGetProperty("internal_status", out var ist) ? ist.GetString()
                       : null;

        DateTime ts = DateTime.UtcNow;
        if (payload.TryGetProperty("created_at", out var ca) && ca.ValueKind == JsonValueKind.Number
            && ca.TryGetInt64(out var cUnix))
            ts = DateTimeOffset.FromUnixTimeSeconds(cUnix).UtcDateTime;

        DateTime? respondBy = null;
        if (payload.TryGetProperty("respond_by", out var rb) && rb.ValueKind == JsonValueKind.Number
            && rb.TryGetInt64(out var rbUnix))
            respondBy = DateTimeOffset.FromUnixTimeSeconds(rbUnix).UtcDateTime;

        return (id, paymentId, amount, currency, reason, resolution, ts, respondBy);
    }
}

/// <summary>Phase 02 §14.1 — <c>payment.dispute.created</c>.</summary>
public sealed class DisputeCreatedHandler : IWebhookEventHandler
{
    private readonly IUnitOfWork _uow;
    private readonly ILogger<DisputeCreatedHandler> _logger;

    public DisputeCreatedHandler(IUnitOfWork uow, ILogger<DisputeCreatedHandler> logger)
    {
        _uow = uow; _logger = logger;
    }

    public string EventType => "payment.dispute.created";

    public async Task<HandlerResult> HandleAsync(
        WebhookEvent record, RazorpayEventEnvelope envelope, JsonElement payload, CancellationToken ct)
    {
        var (id, paymentId, amountPaise, currency, reason, _, ts, respondBy) =
            DisputeEnvelopeHelpers.Parse(payload);
        if (string.IsNullOrEmpty(id))
            return HandlerResult.Skipped("payment.dispute.created payload is missing dispute id.");
        if (string.IsNullOrEmpty(paymentId))
            return HandlerResult.Skipped("payment.dispute.created payload is missing payment_id.");

        var existing = await _uow.Disputes.GetByRazorpayDisputeIdAsync(id, ct);
        if (existing is not null)
            return HandlerResult.Skipped("Dispute already exists (idempotent replay).");

        var payment = await _uow.Payments.GetByRazorpayPaymentIdAsync(paymentId, ct);
        if (payment is null)
        {
            _logger.LogWarning("payment.dispute.created for unknown payment {RazorpayPaymentId}", paymentId);
            return HandlerResult.Skipped($"Unknown Razorpay payment '{paymentId}'.");
        }

        var dispute = Dispute.Open(
            payment.Id,
            id!,
            amountPaise > 0 ? amountPaise / 100m : payment.Amount,
            string.IsNullOrWhiteSpace(currency) ? payment.Currency : currency!,
            string.IsNullOrWhiteSpace(reason) ? "Unknown" : reason!,
            ts,
            respondBy);

        await _uow.Disputes.AddAsync(dispute, ct);
        return HandlerResult.Processed(nameof(Dispute), dispute.Id);
    }
}

/// <summary>
/// Shared base for terminal dispute events (won/lost/closed) — they all locate
/// the dispute by Razorpay id and call a domain method to transition.
/// </summary>
public abstract class DisputeTerminalEventHandlerBase : IWebhookEventHandler
{
    protected readonly IUnitOfWork UnitOfWork;
    protected readonly ILogger Logger;

    protected DisputeTerminalEventHandlerBase(IUnitOfWork uow, ILogger logger)
    {
        UnitOfWork = uow; Logger = logger;
    }

    public abstract string EventType { get; }

    public async Task<HandlerResult> HandleAsync(
        WebhookEvent record, RazorpayEventEnvelope envelope, JsonElement payload, CancellationToken ct)
    {
        var (id, _, _, _, _, resolution, ts, _) = DisputeEnvelopeHelpers.Parse(payload);
        if (string.IsNullOrEmpty(id))
            return HandlerResult.Skipped($"{EventType} payload is missing dispute id.");

        var dispute = await UnitOfWork.Disputes.GetByRazorpayDisputeIdAsync(id, ct);
        if (dispute is null)
        {
            Logger.LogWarning("{EventType} for unknown Razorpay dispute {DisputeId}", EventType, id);
            return HandlerResult.Skipped($"Unknown Razorpay dispute '{id}'.");
        }

        var rv = dispute.RowVersion;
        var result = TryApply(dispute, resolution, ts);
        if (result.Outcome == HandlerOutcome.Processed)
            await UnitOfWork.Disputes.UpdateAsync(dispute, rv, ct);
        return result;
    }

    protected abstract HandlerResult TryApply(Dispute dispute, string? resolution, DateTime ts);
}

/// <summary>Phase 02 §14.2 — <c>payment.dispute.won</c>.</summary>
public sealed class DisputeWonHandler : DisputeTerminalEventHandlerBase
{
    public DisputeWonHandler(IUnitOfWork uow, ILogger<DisputeWonHandler> logger) : base(uow, logger) { }
    public override string EventType => "payment.dispute.won";

    protected override HandlerResult TryApply(Dispute dispute, string? resolution, DateTime ts)
    {
        if (dispute.Status == DisputeStatus.Won)
            return HandlerResult.Skipped("Dispute already Won (idempotent replay).");
        if (dispute.Status is DisputeStatus.Lost or DisputeStatus.Closed)
            return HandlerResult.Skipped(
                $"Cannot transition dispute from {dispute.Status} to Won.");

        dispute.MarkWon(resolution, ts);
        return HandlerResult.Processed(nameof(Dispute), dispute.Id);
    }
}

/// <summary>Phase 02 §14.2 — <c>payment.dispute.lost</c>. The dispute went against us.</summary>
public sealed class DisputeLostHandler : DisputeTerminalEventHandlerBase
{
    public DisputeLostHandler(IUnitOfWork uow, ILogger<DisputeLostHandler> logger) : base(uow, logger) { }
    public override string EventType => "payment.dispute.lost";

    protected override HandlerResult TryApply(Dispute dispute, string? resolution, DateTime ts)
    {
        if (dispute.Status == DisputeStatus.Lost)
            return HandlerResult.Skipped("Dispute already Lost (idempotent replay).");
        if (dispute.Status is DisputeStatus.Won or DisputeStatus.Closed)
            return HandlerResult.Skipped(
                $"Cannot transition dispute from {dispute.Status} to Lost.");

        dispute.MarkLost(resolution, ts);
        return HandlerResult.Processed(nameof(Dispute), dispute.Id);
    }
}

/// <summary>
/// Phase 02 §14.2 — <c>payment.dispute.closed</c>. Issuer withdrew chargeback
/// (no win/loss outcome required).
/// </summary>
public sealed class DisputeClosedHandler : DisputeTerminalEventHandlerBase
{
    public DisputeClosedHandler(IUnitOfWork uow, ILogger<DisputeClosedHandler> logger) : base(uow, logger) { }
    public override string EventType => "payment.dispute.closed";

    protected override HandlerResult TryApply(Dispute dispute, string? resolution, DateTime ts)
    {
        if (dispute.Status == DisputeStatus.Closed)
            return HandlerResult.Skipped("Dispute already Closed (idempotent replay).");
        if (dispute.Status is DisputeStatus.Won or DisputeStatus.Lost)
            return HandlerResult.Skipped(
                $"Cannot close already-resolved dispute (current: {dispute.Status}).");

        dispute.Close(resolution, ts);
        return HandlerResult.Processed(nameof(Dispute), dispute.Id);
    }
}
