using System.Text.Json;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Domain.ValueObjects;

namespace VelocityCredit.Application.Payments.WebhookHandlers;

/// <summary>
/// Shared base for the 8 subscription webhook handlers (Phase 02 §11.3-§11.6).
/// Performs the common subscription_id extraction, mandate lookup, idempotent-status
/// guards, and audit-row population so each subclass only encodes the actual
/// state-machine transition.
/// </summary>
public abstract class SubscriptionEventHandlerBase : IWebhookEventHandler
{
    protected readonly IUnitOfWork UnitOfWork;
    protected readonly ILogger Logger;

    protected SubscriptionEventHandlerBase(IUnitOfWork unitOfWork, ILogger logger)
    {
        UnitOfWork = unitOfWork;
        Logger = logger;
    }

    public abstract string EventType { get; }

    public async Task<HandlerResult> HandleAsync(
        WebhookEvent record,
        RazorpayEventEnvelope envelope,
        JsonElement payload,
        CancellationToken ct)
    {
        var subscriptionId = ExtractSubscriptionId(envelope, payload);
        if (string.IsNullOrEmpty(subscriptionId))
            return HandlerResult.Skipped($"{EventType} payload is missing 'id'/'subscription_id'.");

        var mandate = await UnitOfWork.AutoDebitMandates
            .GetByRazorpaySubscriptionIdAsync(subscriptionId, ct);
        if (mandate is null)
        {
            Logger.LogWarning(
                "{EventType} for unknown Razorpay subscription {SubscriptionId}",
                EventType, subscriptionId);
            return HandlerResult.Skipped(
                $"Unknown Razorpay subscription '{subscriptionId}'.");
        }

        var rowVersion = mandate.RowVersion;
        var result = await ApplyAsync(mandate, envelope, payload, ct);
        if (result.Outcome == HandlerOutcome.Processed)
            await UnitOfWork.AutoDebitMandates.UpdateAsync(mandate, rowVersion, ct);
        return result;
    }

    /// <summary>
    /// Extract the subscription-id from the envelope. Subscription events nest
    /// the entity at <c>payload.subscription.entity</c> with id field <c>id</c>;
    /// charge events arrive with the subscription id at the inner payment level
    /// as <c>subscription_id</c>.
    /// </summary>
    private static string? ExtractSubscriptionId(RazorpayEventEnvelope envelope, JsonElement payload)
    {
        if (payload.ValueKind == JsonValueKind.Object
            && payload.TryGetProperty("id", out var idEl)
            && idEl.ValueKind == JsonValueKind.String)
        {
            var id = idEl.GetString();
            if (!string.IsNullOrEmpty(id) && id.StartsWith("sub_", StringComparison.Ordinal))
                return id;
        }

        // Fallback: subscription.charged carries the subscription id on the inner
        // payment entity as `subscription_id`.
        var paymentEntity = envelope.TryGetEntity("payment");
        if (paymentEntity.ValueKind == JsonValueKind.Object
            && paymentEntity.TryGetProperty("subscription_id", out var subId)
            && subId.ValueKind == JsonValueKind.String)
            return subId.GetString();

        // Final fallback: top-level id even if it doesn't have the sub_ prefix
        // (some test fixtures omit the prefix).
        if (payload.ValueKind == JsonValueKind.Object
            && payload.TryGetProperty("id", out var anyId)
            && anyId.ValueKind == JsonValueKind.String)
            return anyId.GetString();

        return null;
    }

    /// <summary>Apply the per-event state-machine transition.</summary>
    protected abstract Task<HandlerResult> ApplyAsync(
        AutoDebitMandate mandate,
        RazorpayEventEnvelope envelope,
        JsonElement payload,
        CancellationToken ct);

    /// <summary>Convert a Unix-epoch number element to UTC; falls back to <see cref="DateTime.UtcNow"/>.</summary>
    protected static DateTime ReadUtcOrNow(JsonElement payload, string fieldName) =>
        payload.ValueKind == JsonValueKind.Object
        && payload.TryGetProperty(fieldName, out var el)
        && el.ValueKind == JsonValueKind.Number
        && el.TryGetInt64(out var unix)
            ? DateTimeOffset.FromUnixTimeSeconds(unix).UtcDateTime
            : DateTime.UtcNow;
}

/// <summary>Phase 02 §11.3 — <c>subscription.authenticated</c>.</summary>
public sealed class SubscriptionAuthenticatedHandler : SubscriptionEventHandlerBase
{
    public SubscriptionAuthenticatedHandler(IUnitOfWork uow, ILogger<SubscriptionAuthenticatedHandler> logger)
        : base(uow, logger) { }

    public override string EventType => "subscription.authenticated";

    protected override Task<HandlerResult> ApplyAsync(
        AutoDebitMandate mandate, RazorpayEventEnvelope envelope, JsonElement payload, CancellationToken ct)
    {
        if (mandate.Status != MandateStatus.Created)
            return Task.FromResult(HandlerResult.Skipped(
                $"Mandate {mandate.Id} already in status {mandate.Status} (idempotent replay)."));

        var razorpaySubscriptionId = payload.TryGetProperty("id", out var idEl) ? idEl.GetString()! : mandate.RazorpaySubscriptionId!;
        var customerId = payload.TryGetProperty("customer_id", out var cust) ? cust.GetString() : null;
        var authType = payload.TryGetProperty("auth_attempts", out _) ? "emandate" : "upi_autopay";
        if (payload.TryGetProperty("payment_method", out var pm) && pm.ValueKind == JsonValueKind.String)
            authType = pm.GetString() ?? authType;

        if (string.IsNullOrEmpty(customerId))
        {
            Logger.LogWarning("subscription.authenticated for mandate {MandateId} missing customer_id", mandate.Id);
            return Task.FromResult(HandlerResult.Skipped("Payload missing customer_id."));
        }

        mandate.Authenticate(
            razorpaySubscriptionId!,
            customerId!,
            authType,
            mandate.BankAccountLast4,
            ReadUtcOrNow(payload, "authenticated_at"));

        return Task.FromResult(HandlerResult.Processed(nameof(AutoDebitMandate), mandate.Id));
    }
}

/// <summary>Phase 02 §11.4 — <c>subscription.activated</c>.</summary>
public sealed class SubscriptionActivatedHandler : SubscriptionEventHandlerBase
{
    public SubscriptionActivatedHandler(IUnitOfWork uow, ILogger<SubscriptionActivatedHandler> logger)
        : base(uow, logger) { }

    public override string EventType => "subscription.activated";

    protected override Task<HandlerResult> ApplyAsync(
        AutoDebitMandate mandate, RazorpayEventEnvelope envelope, JsonElement payload, CancellationToken ct)
    {
        if (mandate.Status == MandateStatus.Active)
            return Task.FromResult(HandlerResult.Skipped("Mandate already Active (idempotent replay)."));
        if (mandate.Status != MandateStatus.Authenticated)
            return Task.FromResult(HandlerResult.Skipped(
                $"Cannot activate mandate from status {mandate.Status} — out-of-order event."));

        var activatedAt = ReadUtcOrNow(payload, "current_start");
        var nextDebitDate = DateOnly.FromDateTime(
            payload.TryGetProperty("charge_at", out var ch) && ch.ValueKind == JsonValueKind.Number
            && ch.TryGetInt64(out var chUnix)
                ? DateTimeOffset.FromUnixTimeSeconds(chUnix).UtcDateTime
                : activatedAt.AddMonths(1));

        mandate.Activate(activatedAt, nextDebitDate);
        return Task.FromResult(HandlerResult.Processed(nameof(AutoDebitMandate), mandate.Id));
    }
}

/// <summary>
/// Phase 02 §11.5 — <c>subscription.charged</c>. Delegates to
/// <see cref="IRecurringChargePaymentResolver"/> to materialise the payment.
/// </summary>
public sealed class SubscriptionChargedHandler : IWebhookEventHandler
{
    private readonly IRecurringChargePaymentResolver _resolver;
    private readonly ILogger<SubscriptionChargedHandler> _logger;

    public SubscriptionChargedHandler(
        IRecurringChargePaymentResolver resolver,
        ILogger<SubscriptionChargedHandler> logger)
    {
        _resolver = resolver;
        _logger = logger;
    }

    public string EventType => "subscription.charged";

    public async Task<HandlerResult> HandleAsync(
        WebhookEvent record, RazorpayEventEnvelope envelope, JsonElement payload, CancellationToken ct)
    {
        var subscriptionEntity = envelope.TryGetEntity("subscription");
        var paymentEntity = envelope.TryGetEntity("payment");
        if (paymentEntity.ValueKind != JsonValueKind.Object)
            return HandlerResult.Skipped("subscription.charged is missing inner payment entity.");

        var subscriptionId =
            subscriptionEntity.ValueKind == JsonValueKind.Object
            && subscriptionEntity.TryGetProperty("id", out var sid) ? sid.GetString() : null;
        if (string.IsNullOrEmpty(subscriptionId)
            && paymentEntity.TryGetProperty("subscription_id", out var subFallback))
            subscriptionId = subFallback.GetString();
        if (string.IsNullOrEmpty(subscriptionId))
            return HandlerResult.Skipped("subscription.charged is missing subscription id.");

        var paymentId = paymentEntity.TryGetProperty("id", out var pid) ? pid.GetString() : null;
        if (string.IsNullOrEmpty(paymentId))
            return HandlerResult.Skipped("subscription.charged inner payment is missing id.");

        var amountPaise = paymentEntity.TryGetProperty("amount", out var amt)
            && amt.ValueKind == JsonValueKind.Number && amt.TryGetInt64(out var paise) ? paise : 0L;
        if (amountPaise <= 0)
            return HandlerResult.Skipped("subscription.charged inner payment has invalid amount.");

        var chargedAt = paymentEntity.TryGetProperty("created_at", out var cAt)
            && cAt.ValueKind == JsonValueKind.Number && cAt.TryGetInt64(out var cUnix)
                ? DateTimeOffset.FromUnixTimeSeconds(cUnix).UtcDateTime
                : DateTime.UtcNow;

        var method = paymentEntity.TryGetProperty("method", out var m) ? m.GetString() : null;

        try
        {
            var resolution = await _resolver.ResolveAsync(
                subscriptionId!, paymentId!, amountPaise, chargedAt, method, ct);

            if (resolution.AlreadyExisted)
                return HandlerResult.Skipped(
                    $"Recurring charge {paymentId} already booked (idempotent replay).");

            return HandlerResult.Processed(nameof(Payment), resolution.Payment.Id);
        }
        catch (RecurringChargeForUnknownMandateException ex)
        {
            // Surface as Failed so the admin Webhook Inbox flags it for review.
            _logger.LogError(ex,
                "Recurring charge {PaymentId} could not be resolved for subscription {SubscriptionId}",
                paymentId, subscriptionId);
            throw;
        }
    }
}

/// <summary>Phase 02 §11.6 — <c>subscription.halted</c>. Razorpay halts after retries are exhausted.</summary>
public sealed class SubscriptionHaltedHandler : SubscriptionEventHandlerBase
{
    public SubscriptionHaltedHandler(IUnitOfWork uow, ILogger<SubscriptionHaltedHandler> logger)
        : base(uow, logger) { }

    public override string EventType => "subscription.halted";

    protected override Task<HandlerResult> ApplyAsync(
        AutoDebitMandate mandate, RazorpayEventEnvelope envelope, JsonElement payload, CancellationToken ct)
    {
        // Halt is a terminal-failure state on Razorpay's side. Map to Cancel
        // so subsequent charges are blocked; admin can intervene.
        if (mandate.Status is MandateStatus.Cancelled or MandateStatus.Expired)
            return Task.FromResult(HandlerResult.Skipped(
                $"Mandate already {mandate.Status} (idempotent replay)."));

        mandate.Cancel("Razorpay halted subscription after retry exhaustion",
            ReadUtcOrNow(payload, "halted_at"));

        return Task.FromResult(HandlerResult.Processed(nameof(AutoDebitMandate), mandate.Id));
    }
}

/// <summary>Phase 02 §11.6 — <c>subscription.cancelled</c>.</summary>
public sealed class SubscriptionCancelledHandler : SubscriptionEventHandlerBase
{
    public SubscriptionCancelledHandler(IUnitOfWork uow, ILogger<SubscriptionCancelledHandler> logger)
        : base(uow, logger) { }

    public override string EventType => "subscription.cancelled";

    protected override Task<HandlerResult> ApplyAsync(
        AutoDebitMandate mandate, RazorpayEventEnvelope envelope, JsonElement payload, CancellationToken ct)
    {
        if (mandate.Status == MandateStatus.Cancelled)
            return Task.FromResult(HandlerResult.Skipped("Mandate already Cancelled (idempotent replay)."));
        if (mandate.Status == MandateStatus.Expired)
            return Task.FromResult(HandlerResult.Skipped(
                "Mandate already Expired — cannot cancel."));

        mandate.Cancel("Razorpay subscription cancelled",
            ReadUtcOrNow(payload, "cancelled_at"));

        return Task.FromResult(HandlerResult.Processed(nameof(AutoDebitMandate), mandate.Id));
    }
}

/// <summary>Phase 02 §11.6 — <c>subscription.completed</c>. Razorpay marks complete at end-of-term.</summary>
public sealed class SubscriptionCompletedHandler : SubscriptionEventHandlerBase
{
    public SubscriptionCompletedHandler(IUnitOfWork uow, ILogger<SubscriptionCompletedHandler> logger)
        : base(uow, logger) { }

    public override string EventType => "subscription.completed";

    protected override Task<HandlerResult> ApplyAsync(
        AutoDebitMandate mandate, RazorpayEventEnvelope envelope, JsonElement payload, CancellationToken ct)
    {
        if (mandate.Status == MandateStatus.Expired)
            return Task.FromResult(HandlerResult.Skipped("Mandate already Expired (idempotent replay)."));
        if (mandate.Status is MandateStatus.Cancelled)
            return Task.FromResult(HandlerResult.Skipped(
                "Mandate already Cancelled — completion event ignored."));

        // Domain Expire() requires Active or Paused.
        if (mandate.Status is not (MandateStatus.Active or MandateStatus.Paused))
            return Task.FromResult(HandlerResult.Skipped(
                $"Cannot expire mandate from status {mandate.Status} — out-of-order event."));

        mandate.Expire();
        return Task.FromResult(HandlerResult.Processed(nameof(AutoDebitMandate), mandate.Id));
    }
}

/// <summary>Phase 02 §11.6 — <c>subscription.paused</c>. Reflects Razorpay-side pause.</summary>
public sealed class SubscriptionPausedHandler : SubscriptionEventHandlerBase
{
    public SubscriptionPausedHandler(IUnitOfWork uow, ILogger<SubscriptionPausedHandler> logger)
        : base(uow, logger) { }

    public override string EventType => "subscription.paused";

    protected override Task<HandlerResult> ApplyAsync(
        AutoDebitMandate mandate, RazorpayEventEnvelope envelope, JsonElement payload, CancellationToken ct)
    {
        if (mandate.Status == MandateStatus.Paused)
            return Task.FromResult(HandlerResult.Skipped("Mandate already Paused (idempotent replay)."));
        if (mandate.Status != MandateStatus.Active)
            return Task.FromResult(HandlerResult.Skipped(
                $"Cannot pause mandate from status {mandate.Status} — out-of-order event."));

        mandate.Pause();
        return Task.FromResult(HandlerResult.Processed(nameof(AutoDebitMandate), mandate.Id));
    }
}

/// <summary>Phase 02 §11.6 — <c>subscription.resumed</c>.</summary>
public sealed class SubscriptionResumedHandler : SubscriptionEventHandlerBase
{
    public SubscriptionResumedHandler(IUnitOfWork uow, ILogger<SubscriptionResumedHandler> logger)
        : base(uow, logger) { }

    public override string EventType => "subscription.resumed";

    protected override Task<HandlerResult> ApplyAsync(
        AutoDebitMandate mandate, RazorpayEventEnvelope envelope, JsonElement payload, CancellationToken ct)
    {
        if (mandate.Status == MandateStatus.Active)
            return Task.FromResult(HandlerResult.Skipped("Mandate already Active (idempotent replay)."));
        if (mandate.Status != MandateStatus.Paused)
            return Task.FromResult(HandlerResult.Skipped(
                $"Cannot resume mandate from status {mandate.Status} — out-of-order event."));

        var nextDebitDate = DateOnly.FromDateTime(
            payload.TryGetProperty("charge_at", out var ch) && ch.ValueKind == JsonValueKind.Number
            && ch.TryGetInt64(out var chUnix)
                ? DateTimeOffset.FromUnixTimeSeconds(chUnix).UtcDateTime
                : DateTime.UtcNow.AddMonths(1));

        mandate.Resume(nextDebitDate);
        return Task.FromResult(HandlerResult.Processed(nameof(AutoDebitMandate), mandate.Id));
    }
}
