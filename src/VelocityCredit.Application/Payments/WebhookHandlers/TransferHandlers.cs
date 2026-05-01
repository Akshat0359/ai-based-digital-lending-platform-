using System.Text.Json;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Domain.ValueObjects;

namespace VelocityCredit.Application.Payments.WebhookHandlers;

/// <summary>
/// Phase 02 §12 — WS-4 Disbursement / Routes webhook handlers.
/// Replaces the existing <c>DisbursementStatusPollingJob</c> with
/// authoritative push-based updates while keeping the polling job as a
/// safety net.
/// </summary>
internal static class TransferEnvelopeHelpers
{
    public static (string? id, string? utr, string? failureReason, DateTime ts, JsonElement entity)
        Parse(JsonElement payload)
    {
        if (payload.ValueKind != JsonValueKind.Object)
            return (null, null, null, DateTime.UtcNow, default);

        var id = payload.TryGetProperty("id", out var idEl) ? idEl.GetString() : null;
        var utr = payload.TryGetProperty("utr", out var utrEl) ? utrEl.GetString() : null;
        if (string.IsNullOrEmpty(utr) && payload.TryGetProperty("recipient_settlement_id", out var rs))
            utr = rs.GetString();

        string? failure = null;
        if (payload.TryGetProperty("error", out var errEl) && errEl.ValueKind == JsonValueKind.Object)
        {
            if (errEl.TryGetProperty("description", out var desc))
                failure = desc.GetString();
        }
        if (string.IsNullOrEmpty(failure) && payload.TryGetProperty("failure_reason", out var fr))
            failure = fr.GetString();

        var ts = payload.TryGetProperty("processed_at", out var pa) && pa.ValueKind == JsonValueKind.Number
            && pa.TryGetInt64(out var pUnix)
                ? DateTimeOffset.FromUnixTimeSeconds(pUnix).UtcDateTime
                : payload.TryGetProperty("created_at", out var ca) && ca.ValueKind == JsonValueKind.Number
                  && ca.TryGetInt64(out var cUnix)
                    ? DateTimeOffset.FromUnixTimeSeconds(cUnix).UtcDateTime
                    : DateTime.UtcNow;

        return (id, utr, failure, ts, payload);
    }
}

/// <summary>Phase 02 §12.1 — <c>transfer.processed</c>. Bank confirmed credit (UTR present).</summary>
public sealed class TransferProcessedHandler : IWebhookEventHandler
{
    private readonly IUnitOfWork _uow;
    private readonly ILogger<TransferProcessedHandler> _logger;

    public TransferProcessedHandler(IUnitOfWork uow, ILogger<TransferProcessedHandler> logger)
    {
        _uow = uow; _logger = logger;
    }

    public string EventType => "transfer.processed";

    public async Task<HandlerResult> HandleAsync(
        WebhookEvent record, RazorpayEventEnvelope envelope, JsonElement payload, CancellationToken ct)
    {
        var (id, utr, _, ts, _) = TransferEnvelopeHelpers.Parse(payload);
        if (string.IsNullOrEmpty(id))
            return HandlerResult.Skipped("transfer.processed payload is missing id.");
        if (string.IsNullOrEmpty(utr))
            return HandlerResult.Skipped("transfer.processed payload is missing utr.");

        var transfer = await _uow.DisbursementTransfers.GetByRazorpayTransferIdAsync(id, ct);
        if (transfer is null)
        {
            _logger.LogWarning("transfer.processed for unknown Razorpay transfer {TransferId}", id);
            return HandlerResult.Skipped($"Unknown Razorpay transfer '{id}'.");
        }

        if (transfer.Status == DisbursementStatus.Completed)
            return HandlerResult.Skipped("Transfer already Completed (idempotent replay).");
        if (transfer.Status is DisbursementStatus.Failed or DisbursementStatus.Reversed)
            return HandlerResult.Skipped(
                $"Out-of-order transfer.processed against {transfer.Status} transfer.");

        var rowVersion = transfer.RowVersion;
        transfer.MarkAsCompleted(utr, ts);
        transfer.RecordWebhookSync(record.Id);
        await _uow.DisbursementTransfers.UpdateAsync(transfer, rowVersion, ct);

        // Phase 02 §12.1, §16.1 — append a Disbursement row to the merchant
        // funding ledger so the WS-8 funding chart reflects the outflow. The
        // (Source, ReferenceId) unique index protects against double-posting on
        // webhook redeliveries; the explicit lookup short-circuits the common
        // path before the unique-index round-trip.
        const string ledgerSource = "RazorpayWebhook:transfer.processed";
        var existingLedger = await _uow.MerchantFundingLedger
            .GetByReferenceAsync(ledgerSource, id, ct);
        if (existingLedger is null)
        {
            var ledgerRow = MerchantFundingLedger.RecordDisbursement(
                occurredAt: ts,
                amount: transfer.Amount,
                disbursementTransferId: transfer.Id,
                source: ledgerSource,
                referenceId: id,
                balanceAfter: null,
                notes: $"Razorpay transfer {id} (UTR {utr}) credited.");
            await _uow.MerchantFundingLedger.AddAsync(ledgerRow, ct);
        }

        return HandlerResult.Processed(nameof(DisbursementTransfer), transfer.Id);
    }
}

/// <summary>Phase 02 §12.1 — <c>transfer.failed</c>.</summary>
public sealed class TransferFailedHandler : IWebhookEventHandler
{
    private readonly IUnitOfWork _uow;
    private readonly ILogger<TransferFailedHandler> _logger;

    public TransferFailedHandler(IUnitOfWork uow, ILogger<TransferFailedHandler> logger)
    {
        _uow = uow; _logger = logger;
    }

    public string EventType => "transfer.failed";

    public async Task<HandlerResult> HandleAsync(
        WebhookEvent record, RazorpayEventEnvelope envelope, JsonElement payload, CancellationToken ct)
    {
        var (id, _, failure, _, _) = TransferEnvelopeHelpers.Parse(payload);
        if (string.IsNullOrEmpty(id))
            return HandlerResult.Skipped("transfer.failed payload is missing id.");

        var transfer = await _uow.DisbursementTransfers.GetByRazorpayTransferIdAsync(id, ct);
        if (transfer is null)
        {
            _logger.LogWarning("transfer.failed for unknown Razorpay transfer {TransferId}", id);
            return HandlerResult.Skipped($"Unknown Razorpay transfer '{id}'.");
        }

        if (transfer.Status == DisbursementStatus.Failed)
            return HandlerResult.Skipped("Transfer already Failed (idempotent replay).");
        if (transfer.Status is DisbursementStatus.Completed or DisbursementStatus.Reversed)
            return HandlerResult.Skipped(
                $"Out-of-order transfer.failed against {transfer.Status} transfer.");

        var rowVersion = transfer.RowVersion;
        transfer.MarkAsFailed(string.IsNullOrWhiteSpace(failure) ? "Razorpay transfer failed" : failure!);
        transfer.RecordWebhookSync(record.Id);
        await _uow.DisbursementTransfers.UpdateAsync(transfer, rowVersion, ct);

        return HandlerResult.Processed(nameof(DisbursementTransfer), transfer.Id);
    }
}

/// <summary>
/// Phase 02 §12.1 — <c>transfer.reversed</c>. Rare: bank reversed a previously-credited
/// transfer. Maps to <see cref="DisbursementStatus.Reversed"/> via the existing
/// domain method <see cref="DisbursementTransfer.Reverse"/>.
/// </summary>
public sealed class TransferReversedHandler : IWebhookEventHandler
{
    private readonly IUnitOfWork _uow;
    private readonly ILogger<TransferReversedHandler> _logger;

    public TransferReversedHandler(IUnitOfWork uow, ILogger<TransferReversedHandler> logger)
    {
        _uow = uow; _logger = logger;
    }

    public string EventType => "transfer.reversed";

    public async Task<HandlerResult> HandleAsync(
        WebhookEvent record, RazorpayEventEnvelope envelope, JsonElement payload, CancellationToken ct)
    {
        var (id, _, failure, _, _) = TransferEnvelopeHelpers.Parse(payload);
        if (string.IsNullOrEmpty(id))
            return HandlerResult.Skipped("transfer.reversed payload is missing id.");

        var transfer = await _uow.DisbursementTransfers.GetByRazorpayTransferIdAsync(id, ct);
        if (transfer is null)
        {
            _logger.LogWarning("transfer.reversed for unknown Razorpay transfer {TransferId}", id);
            return HandlerResult.Skipped($"Unknown Razorpay transfer '{id}'.");
        }

        if (transfer.Status == DisbursementStatus.Reversed)
            return HandlerResult.Skipped("Transfer already Reversed (idempotent replay).");
        if (transfer.Status != DisbursementStatus.Completed)
            return HandlerResult.Skipped(
                $"Cannot reverse transfer in status {transfer.Status}.");

        var rowVersion = transfer.RowVersion;
        transfer.Reverse(string.IsNullOrWhiteSpace(failure) ? "Razorpay reversed transfer" : failure!);
        transfer.RecordWebhookSync(record.Id);
        await _uow.DisbursementTransfers.UpdateAsync(transfer, rowVersion, ct);

        return HandlerResult.Processed(nameof(DisbursementTransfer), transfer.Id);
    }
}
