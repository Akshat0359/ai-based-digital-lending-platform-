using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Domain.ValueObjects;
using VelocityCredit.Infrastructure.Logging;
using VelocityCredit.Infrastructure.Options;
using VelocityCredit.Infrastructure.Persistence;
using VelocityCredit.Infrastructure.Telemetry;

namespace VelocityCredit.Infrastructure.Services.Razorpay;

/// <summary>
/// Default <see cref="IWebhookDispatcher"/>. Verifies signature, persists the
/// audit row (always — even on handler failure), enforces idempotency on
/// <c>WebhookEvents.RazorpayEventId</c>, and dispatches to the right
/// <see cref="IWebhookEventHandler"/>. Phase 02 §10.1.
/// </summary>
public sealed class WebhookDispatcher : IWebhookDispatcher
{
    internal const int SqlDuplicateKeyErrorUnique = 2601;
    internal const int SqlDuplicateKeyErrorPk = 2627;

    private readonly IRazorpayService _razorpay;
    private readonly ApplicationDbContext _db;
    private readonly IReadOnlyDictionary<string, IWebhookEventHandler> _handlers;
    private readonly RazorpayOptions _options;
    private readonly ITimeProvider _time;
    private readonly RazorpayMetrics? _metrics;
    private readonly ILogger<WebhookDispatcher> _logger;

    public WebhookDispatcher(
        IRazorpayService razorpay,
        ApplicationDbContext db,
        IEnumerable<IWebhookEventHandler> handlers,
        IOptions<RazorpayOptions> options,
        ITimeProvider time,
        ILogger<WebhookDispatcher> logger,
        RazorpayMetrics? metrics = null)
    {
        _razorpay = razorpay;
        _db = db;
        _options = options.Value;
        _time = time;
        _metrics = metrics;
        _logger = logger;

        // Build the registry once — duplicate event types fail-fast at construction.
        var map = new Dictionary<string, IWebhookEventHandler>(StringComparer.OrdinalIgnoreCase);
        foreach (var handler in handlers)
        {
            if (string.IsNullOrWhiteSpace(handler.EventType))
                throw new InvalidOperationException(
                    $"Webhook handler {handler.GetType().FullName} has an empty EventType.");
            if (map.TryGetValue(handler.EventType, out var existing))
                throw new InvalidOperationException(
                    $"Two webhook handlers registered for '{handler.EventType}': " +
                    $"{existing.GetType().FullName} and {handler.GetType().FullName}.");
            map[handler.EventType] = handler;
        }
        _handlers = map;
    }

    public async Task<Result> DispatchAsync(
        string rawBody,
        string signatureHeader,
        string? sourceIp,
        CancellationToken ct)
    {
        // Phase 04 §30.2 — outermost dispatcher span. Tags are populated as
        // we learn more (event type, mode, outcome).
        using var dispatchSpan = RazorpayActivitySource.Source.StartActivity(
            RazorpayActivitySource.WebhookDispatchSpan,
            System.Diagnostics.ActivityKind.Server);
        dispatchSpan?.SetTag("razorpay.mode", _options.Mode.ToString());

        // 1. IP allow-list — Live only.
        if (_options.Mode == RazorpayMode.Live && !IsAllowedIp(sourceIp))
        {
            _logger.LogWarning(
                "Rejected Razorpay webhook from disallowed IP {SourceIp} in Live mode",
                Redact(sourceIp));
            dispatchSpan?.SetTag("razorpay.outcome", "rejected.ip");
            dispatchSpan?.SetStatus(System.Diagnostics.ActivityStatusCode.Error, "ip-not-allowed");
            return Result.Failure("Source IP is not on the Razorpay webhook allow-list.");
        }

        if (string.IsNullOrWhiteSpace(rawBody))
        {
            dispatchSpan?.SetTag("razorpay.outcome", "rejected.empty_body");
            return Result.Failure("Webhook body is empty.");
        }
        if (string.IsNullOrWhiteSpace(signatureHeader))
        {
            dispatchSpan?.SetTag("razorpay.outcome", "rejected.missing_signature");
            return Result.Failure("Missing X-Razorpay-Signature header.");
        }

        // 2. HMAC verify.
        if (!_razorpay.VerifyWebhookSignature(rawBody, signatureHeader))
        {
            _logger.LogWarning("Rejected Razorpay webhook with invalid signature");
            dispatchSpan?.SetTag("razorpay.outcome", "rejected.bad_signature");
            dispatchSpan?.SetStatus(System.Diagnostics.ActivityStatusCode.Error, "bad-signature");
            return Result.Failure("Invalid webhook signature.");
        }

        // 3. Parse envelope.
        RazorpayEventEnvelope envelope;
        using (var doc = TryParseJson(rawBody, out var parseError))
        {
            if (doc is null)
            {
                // Phase 04 §27.1 — when bodies fail to parse, log a *redacted*
                // slice (first 256 bytes, secrets / card / vpa / bank_account
                // stripped) so on-call can diagnose without leaking PII into
                // observability sinks. Wrapped in IsEnabled so we don't pay the
                // redaction cost on production log levels.
                if (_logger.IsEnabled(LogLevel.Debug))
                {
                    _logger.LogDebug(
                        "Razorpay webhook body rejected as malformed: {RedactedSlice}",
                        RazorpayLogRedactor.RedactJson(Truncate(rawBody, 256)));
                }
                dispatchSpan?.SetTag("razorpay.outcome", "rejected.malformed");
                return Result.Failure(parseError ?? "Malformed webhook body.");
            }

            try
            {
                envelope = ParseEnvelope(doc.RootElement, rawBody, signatureHeader);
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex,
                    "Razorpay webhook envelope was missing required fields. Redacted preview: {RedactedSlice}",
                    RazorpayLogRedactor.RedactJson(Truncate(rawBody, 256)));
                dispatchSpan?.SetTag("razorpay.outcome", "rejected.invalid_envelope");
                return Result.Failure(ex.Message);
            }
        }

        dispatchSpan?.SetTag("razorpay.event_id", envelope.Id);
        dispatchSpan?.SetTag("razorpay.event_type", envelope.Event);

        // §18.4 — events_received counter (post-signature, post-parse).
        _metrics?.WebhookEventsReceived.Add(
            1,
            new KeyValuePair<string, object?>("event_type", envelope.Event),
            new KeyValuePair<string, object?>("mode", _options.Mode.ToString()));

        // 4. Persist audit row + idempotency check.
        // Fast path: explicit lookup short-circuits Razorpay's at-least-once
        // redeliveries without burning an INSERT round-trip. Race path: the
        // unique index on RazorpayEventId is the durable safety net for
        // simultaneous redeliveries (DbUpdateException catch below).
        var existing = await _db.WebhookEvents
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.RazorpayEventId == envelope.Id, ct);
        if (existing is not null)
        {
            _logger.LogInformation(
                "Webhook redelivery for event {RazorpayEventId} (event type {EventType}) — already in status {Status}",
                envelope.Id, envelope.Event, existing.Status);
            return Result.Success();
        }

        WebhookEvent record;
        try
        {
            record = WebhookEvent.Receive(
                envelope.Id, envelope.Event, envelope.AccountId,
                rawBody, signatureHeader, _time.UtcNow);
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Webhook envelope rejected by domain invariants: {Reason}", ex.Message);
            return Result.Failure(ex.Message);
        }

        await _db.WebhookEvents.AddAsync(record, ct);

        // Phase 04 §30.2 — persist span around the audit-row INSERT.
        using (var persistSpan = RazorpayActivitySource.Source.StartActivity(
            RazorpayActivitySource.WebhookPersistSpan,
            System.Diagnostics.ActivityKind.Internal))
        {
            persistSpan?.SetTag("razorpay.event_id", envelope.Id);
            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (IsDuplicateKey(ex))
            {
                // 4a. Race-condition redelivery — two webhook deliveries hitting
                // the unique index simultaneously. Ack with 200.
                _db.ChangeTracker.Clear();
                _logger.LogInformation(
                    "Webhook redelivery race detected for event {RazorpayEventId}",
                    envelope.Id);
                persistSpan?.SetTag("razorpay.outcome", "duplicate.race");
                dispatchSpan?.SetTag("razorpay.outcome", "duplicate.race");
                return Result.Success();
            }
        }

        // 5. Resolve handler.
        if (!_handlers.TryGetValue(envelope.Event, out var handler))
        {
            record.MarkDispatched();
            record.MarkSkipped($"No handler registered for '{envelope.Event}'", _time.UtcNow);
            await _db.SaveChangesAsync(ct);
            _logger.LogDebug("Skipped Razorpay webhook event {EventType} (no handler)", envelope.Event);
            return Result.Success();
        }

        // 6. Dispatch.
        record.MarkDispatched();
        var dispatchStart = System.Diagnostics.Stopwatch.GetTimestamp();

        HandlerResult outcome;
        // Phase 04 §30.2 — per-handler span scoped to the handler invocation.
        using (var handleSpan = RazorpayActivitySource.Source.StartActivity(
            RazorpayActivitySource.WebhookHandleSpan(envelope.Event),
            System.Diagnostics.ActivityKind.Internal))
        {
            handleSpan?.SetTag("razorpay.event_id", envelope.Id);
            handleSpan?.SetTag("razorpay.event_type", envelope.Event);
            handleSpan?.SetTag("razorpay.handler", handler.GetType().Name);

            try
            {
                var payloadSlice = ExtractPrimaryPayload(envelope);
                outcome = await handler.HandleAsync(record, envelope, payloadSlice, ct);
                handleSpan?.SetTag("razorpay.outcome", outcome.Outcome.ToString());
            }
            catch (OperationCanceledException)
            {
                handleSpan?.SetStatus(System.Diagnostics.ActivityStatusCode.Error, "cancelled");
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Webhook handler {Handler} threw for event {EventType} (id {RazorpayEventId})",
                    handler.GetType().Name, envelope.Event, envelope.Id);

                handleSpan?.SetStatus(System.Diagnostics.ActivityStatusCode.Error, ex.GetType().Name);
                handleSpan?.SetTag("razorpay.outcome", "failed");
                dispatchSpan?.SetStatus(System.Diagnostics.ActivityStatusCode.Error, ex.GetType().Name);

                _metrics?.WebhookEventsFailed.Add(
                    1,
                    new KeyValuePair<string, object?>("event_type", envelope.Event),
                    new KeyValuePair<string, object?>("error_class", ex.GetType().Name));
                _metrics?.WebhookDispatchDurationMs.Record(
                    System.Diagnostics.Stopwatch.GetElapsedTime(dispatchStart).TotalMilliseconds,
                    new KeyValuePair<string, object?>("event_type", envelope.Event));

                // Discard partial domain mutations from the failed handler so we
                // don't accidentally commit them alongside the failure marker.
                _db.ChangeTracker.Clear();
                record.MarkFailed(TruncateForAudit(ex.ToString()), _time.UtcNow);
                _db.WebhookEvents.Update(record);
                await _db.SaveChangesAsync(ct);

                // Return Success so Razorpay does not infinitely redeliver — admin
                // retries via the Webhook Inbox.
                return Result.Success();
            }
        }

        _metrics?.WebhookDispatchDurationMs.Record(
            System.Diagnostics.Stopwatch.GetElapsedTime(dispatchStart).TotalMilliseconds,
            new KeyValuePair<string, object?>("event_type", envelope.Event));
        _metrics?.WebhookEventsProcessed.Add(
            1,
            new KeyValuePair<string, object?>("event_type", envelope.Event));

        // 7. Persist outcome.
        if (outcome.Outcome == HandlerOutcome.Skipped)
            record.MarkSkipped(outcome.SkipReason ?? "Handler returned Skipped", _time.UtcNow);
        else
            record.MarkProcessed(outcome.RelatedEntityType, outcome.RelatedEntityId, _time.UtcNow);

        await _db.SaveChangesAsync(ct);
        dispatchSpan?.SetTag("razorpay.outcome", outcome.Outcome.ToString());
        return Result.Success();
    }

    private bool IsAllowedIp(string? sourceIp)
    {
        if (string.IsNullOrWhiteSpace(sourceIp))
            return false;

        var canonical = CanonicaliseIp(sourceIp);

        if (_options.WebhookIpAllowList is { Length: > 0 } list)
        {
            foreach (var entry in list)
            {
                if (string.IsNullOrWhiteSpace(entry))
                    continue;

                if (entry.Contains('/'))
                {
                    if (TryMatchCidr(entry, canonical))
                        return true;
                }
                else if (string.Equals(CanonicaliseIp(entry), canonical, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }
        return false;
    }

    internal static string CanonicaliseIp(string raw)
    {
        var s = raw.Trim();
        if (s.StartsWith('[') && s.EndsWith(']'))
            s = s[1..^1];
        const string mapped = "::ffff:";
        if (s.StartsWith(mapped, StringComparison.OrdinalIgnoreCase))
            s = s[mapped.Length..];
        return s;
    }

    internal static bool TryMatchCidr(string cidr, string ip)
    {
        var slash = cidr.IndexOf('/');
        if (slash <= 0)
            return false;
        if (!IPAddress.TryParse(cidr[..slash], out var network))
            return false;
        if (!int.TryParse(cidr[(slash + 1)..], out var prefix))
            return false;
        if (!IPAddress.TryParse(ip, out var address))
            return false;
        if (address.AddressFamily != network.AddressFamily)
            return false;

        var addressBytes = address.GetAddressBytes();
        var networkBytes = network.GetAddressBytes();
        if (addressBytes.Length != networkBytes.Length)
            return false;
        if (prefix < 0 || prefix > addressBytes.Length * 8)
            return false;

        var bits = prefix;
        for (var i = 0; i < addressBytes.Length; i++)
        {
            if (bits >= 8)
            {
                if (addressBytes[i] != networkBytes[i]) return false;
                bits -= 8;
            }
            else if (bits > 0)
            {
                var mask = (byte)(0xFF << (8 - bits));
                if ((addressBytes[i] & mask) != (networkBytes[i] & mask)) return false;
                bits = 0;
            }
            else
            {
                break;
            }
        }
        return true;
    }

    private static string Redact(string? sourceIp) =>
        string.IsNullOrWhiteSpace(sourceIp) ? "<missing>" : sourceIp;

    private static string Truncate(string s, int maxChars) =>
        string.IsNullOrEmpty(s) || s.Length <= maxChars ? s : s.Substring(0, maxChars);

    private static JsonDocument? TryParseJson(string rawBody, out string? error)
    {
        try
        {
            error = null;
            return JsonDocument.Parse(rawBody);
        }
        catch (JsonException ex)
        {
            error = "Malformed webhook body: " + ex.Message;
            return null;
        }
    }

    internal static RazorpayEventEnvelope ParseEnvelope(
        JsonElement root, string rawBody, string signature)
    {
        if (root.ValueKind != JsonValueKind.Object)
            throw new InvalidOperationException("Webhook body must be a JSON object.");

        if (!root.TryGetProperty("id", out var idEl) || idEl.ValueKind != JsonValueKind.String
            || string.IsNullOrWhiteSpace(idEl.GetString()))
            throw new InvalidOperationException("Webhook envelope is missing the top-level 'id' field.");

        if (!root.TryGetProperty("event", out var evtEl) || evtEl.ValueKind != JsonValueKind.String
            || string.IsNullOrWhiteSpace(evtEl.GetString()))
            throw new InvalidOperationException("Webhook envelope is missing the top-level 'event' field.");

        var id = idEl.GetString()!;
        var evt = evtEl.GetString()!;
        var accountId = root.TryGetProperty("account_id", out var aid) && aid.ValueKind == JsonValueKind.String
            ? aid.GetString()
            : null;

        var contains = new List<string>();
        if (root.TryGetProperty("contains", out var cEl) && cEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in cEl.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String)
                {
                    var s = item.GetString();
                    if (!string.IsNullOrWhiteSpace(s))
                        contains.Add(s);
                }
            }
        }

        DateTimeOffset createdAt = DateTimeOffset.UtcNow;
        if (root.TryGetProperty("created_at", out var caEl) && caEl.ValueKind == JsonValueKind.Number
            && caEl.TryGetInt64(out var unix))
        {
            createdAt = DateTimeOffset.FromUnixTimeSeconds(unix);
        }

        var payload = root.TryGetProperty("payload", out var p) && p.ValueKind == JsonValueKind.Object
            ? p.Clone()
            : default;

        return new RazorpayEventEnvelope(id, evt, accountId, contains, createdAt, payload, rawBody, signature);
    }

    internal static JsonElement ExtractPrimaryPayload(RazorpayEventEnvelope envelope)
    {
        // First entity slice from `contains` (e.g. payment.captured → payment).
        if (envelope.Contains is { Count: > 0 })
        {
            foreach (var key in envelope.Contains)
            {
                var entity = envelope.TryGetEntity(key);
                if (entity.ValueKind != JsonValueKind.Undefined)
                    return entity;
            }
        }
        return envelope.Payload;
    }

    internal static bool IsDuplicateKey(DbUpdateException ex)
    {
        var inner = ex.InnerException;
        while (inner is not null)
        {
            var t = inner.GetType();
            if (string.Equals(t.Name, "SqlException", StringComparison.Ordinal)
                || string.Equals(t.Name, "SqliteException", StringComparison.Ordinal))
            {
                var prop = t.GetProperty("Number") ?? t.GetProperty("SqliteErrorCode");
                if (prop?.GetValue(inner) is int n
                    && (n == SqlDuplicateKeyErrorUnique
                        || n == SqlDuplicateKeyErrorPk
                        || n == 19
                        || n == 2067))
                {
                    return true;
                }
            }
            inner = inner.InnerException;
        }
        return ex.Message.Contains("duplicate", StringComparison.OrdinalIgnoreCase)
            || ex.Message.Contains("unique constraint", StringComparison.OrdinalIgnoreCase);
    }

    private static string TruncateForAudit(string s) =>
        s.Length > WebhookEvent.MaxLastErrorChars ? s[..WebhookEvent.MaxLastErrorChars] : s;

    /// <inheritdoc />
    public async Task<Result> RetryAsync(Guid webhookEventId, CancellationToken ct)
    {
        var record = await _db.WebhookEvents.FirstOrDefaultAsync(e => e.Id == webhookEventId, ct);
        if (record is null)
            return Result.Failure("Webhook event not found.");

        // Only Failed rows can be retried — Received/Dispatched are in-flight,
        // Processed/Skipped are terminal.
        if (record.Status != WebhookEventStatus.Failed)
            return Result.Failure(
                $"Cannot retry a webhook event in status '{record.Status}'.");

        // Re-parse the persisted body (already HMAC-verified at original receipt).
        RazorpayEventEnvelope envelope;
        using (var doc = TryParseJson(record.RawBody, out var parseError))
        {
            if (doc is null)
                return Result.Failure(parseError ?? "Persisted body is no longer parseable.");
            try
            {
                envelope = ParseEnvelope(doc.RootElement, record.RawBody, record.Signature);
            }
            catch (InvalidOperationException ex)
            {
                return Result.Failure(ex.Message);
            }
        }

        if (!_handlers.TryGetValue(envelope.Event, out var handler))
        {
            record.MarkDispatched();
            record.MarkSkipped($"No handler registered for '{envelope.Event}'", _time.UtcNow);
            await _db.SaveChangesAsync(ct);
            return Result.Success();
        }

        record.MarkDispatched();
        var dispatchStart = System.Diagnostics.Stopwatch.GetTimestamp();
        HandlerResult outcome;
        try
        {
            var payloadSlice = ExtractPrimaryPayload(envelope);
            outcome = await handler.HandleAsync(record, envelope, payloadSlice, ct);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Webhook retry — handler {Handler} threw for event {EventType} (id {RazorpayEventId})",
                handler.GetType().Name, envelope.Event, envelope.Id);
            _metrics?.WebhookEventsFailed.Add(
                1,
                new KeyValuePair<string, object?>("event_type", envelope.Event),
                new KeyValuePair<string, object?>("error_class", ex.GetType().Name));
            _metrics?.WebhookDispatchDurationMs.Record(
                System.Diagnostics.Stopwatch.GetElapsedTime(dispatchStart).TotalMilliseconds,
                new KeyValuePair<string, object?>("event_type", envelope.Event));

            _db.ChangeTracker.Clear();
            // Reload the record after the clear so EF tracks the failure update.
            var reload = await _db.WebhookEvents.FirstAsync(e => e.Id == webhookEventId, ct);
            // Domain rule: MarkFailed requires Dispatched. We forced Dispatched
            // above, but the change-tracker clear discarded that mutation.
            // Replay the transition on the freshly-loaded row.
            if (reload.Status == WebhookEventStatus.Failed)
                reload.MarkDispatched();
            reload.MarkFailed(TruncateForAudit(ex.ToString()), _time.UtcNow);
            await _db.SaveChangesAsync(ct);
            return Result.Failure($"Handler raised on retry: {ex.Message}");
        }

        _metrics?.WebhookDispatchDurationMs.Record(
            System.Diagnostics.Stopwatch.GetElapsedTime(dispatchStart).TotalMilliseconds,
            new KeyValuePair<string, object?>("event_type", envelope.Event));
        _metrics?.WebhookEventsProcessed.Add(
            1,
            new KeyValuePair<string, object?>("event_type", envelope.Event));

        if (outcome.Outcome == HandlerOutcome.Skipped)
            record.MarkSkipped(outcome.SkipReason ?? "Handler returned Skipped", _time.UtcNow);
        else
            record.MarkProcessed(outcome.RelatedEntityType, outcome.RelatedEntityId, _time.UtcNow);

        await _db.SaveChangesAsync(ct);
        return Result.Success();
    }
}
