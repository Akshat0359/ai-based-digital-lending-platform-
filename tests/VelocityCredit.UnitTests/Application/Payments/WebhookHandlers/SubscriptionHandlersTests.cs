using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Repositories.Payments;
using VelocityCredit.Application.Payments.WebhookHandlers;
using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Domain.ValueObjects;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Payments.WebhookHandlers;

/// <summary>
/// Unit tests for the 7 mandate-state subscription webhook handlers (everything
/// except <c>subscription.charged</c>, which is covered by the resolver tests).
/// Phase 02 §11.3 – §11.6.
/// </summary>
public class SubscriptionHandlersTests
{
    private readonly Mock<IUnitOfWork> _uow = new();
    private readonly Mock<IAutoDebitMandateRepository> _mandates = new();

    public SubscriptionHandlersTests()
    {
        _uow.SetupGet(u => u.AutoDebitMandates).Returns(_mandates.Object);
    }

    private static (RazorpayEventEnvelope env, JsonElement payload) BuildSubscriptionEnvelope(
        string eventType, string subId, object? extra = null)
    {
        var entity = new Dictionary<string, object?>
        {
            ["id"] = subId,
            ["customer_id"] = "cust_1",
            ["payment_method"] = "upi_autopay",
        };
        if (extra is not null)
            foreach (var kv in extra.GetType().GetProperties())
                entity[kv.Name] = kv.GetValue(extra);

        var raw = JsonSerializer.Serialize(new
        {
            id = "evt_test",
            entity = "event",
            @event = eventType,
            contains = new[] { "subscription" },
            payload = new { subscription = new { entity } },
        });
        var doc = JsonDocument.Parse(raw);
        var env = global::VelocityCredit.Infrastructure.Services.Razorpay.WebhookDispatcher
            .ParseEnvelope(doc.RootElement, raw, "sig");
        return (env, env.TryGetEntity("subscription"));
    }

    private static WebhookEvent NewRecord(string evt) =>
        WebhookEvent.Receive("evt_test", evt, "acc", "{}", "sig", DateTime.UtcNow);

    private static AutoDebitMandate Mandate(MandateStatus status, string subId = "sub_1") =>
        new()
        {
            Id = Guid.NewGuid(),
            LoanId = Guid.NewGuid(),
            BorrowerId = Guid.NewGuid(),
            RazorpaySubscriptionId = subId,
            Status = status,
            MaxAmount = 10000m,
            Frequency = "monthly",
        };

    // ── subscription.authenticated ────────────────────────────────────────────

    [Fact]
    public async Task Authenticated_skips_when_mandate_unknown()
    {
        var (env, p) = BuildSubscriptionEnvelope("subscription.authenticated", "sub_404");
        _mandates.Setup(m => m.GetByRazorpaySubscriptionIdAsync("sub_404", default)).ReturnsAsync((AutoDebitMandate?)null);
        var h = new SubscriptionAuthenticatedHandler(_uow.Object, NullLogger<SubscriptionAuthenticatedHandler>.Instance);

        var r = await h.HandleAsync(NewRecord("subscription.authenticated"), env, p, default);

        r.Outcome.Should().Be(HandlerOutcome.Skipped);
        r.SkipReason.Should().Contain("sub_404");
    }

    [Fact]
    public async Task Authenticated_skips_when_already_authenticated()
    {
        var m = Mandate(MandateStatus.Authenticated);
        var (env, p) = BuildSubscriptionEnvelope("subscription.authenticated", "sub_1");
        _mandates.Setup(r => r.GetByRazorpaySubscriptionIdAsync("sub_1", default)).ReturnsAsync(m);
        var h = new SubscriptionAuthenticatedHandler(_uow.Object, NullLogger<SubscriptionAuthenticatedHandler>.Instance);

        var r = await h.HandleAsync(NewRecord("subscription.authenticated"), env, p, default);

        r.Outcome.Should().Be(HandlerOutcome.Skipped);
        m.Status.Should().Be(MandateStatus.Authenticated);
    }

    [Fact]
    public async Task Authenticated_transitions_created_to_authenticated()
    {
        var m = Mandate(MandateStatus.Created);
        var (env, p) = BuildSubscriptionEnvelope("subscription.authenticated", "sub_1");
        _mandates.Setup(r => r.GetByRazorpaySubscriptionIdAsync("sub_1", default)).ReturnsAsync(m);
        var h = new SubscriptionAuthenticatedHandler(_uow.Object, NullLogger<SubscriptionAuthenticatedHandler>.Instance);

        var r = await h.HandleAsync(NewRecord("subscription.authenticated"), env, p, default);

        r.Outcome.Should().Be(HandlerOutcome.Processed);
        m.Status.Should().Be(MandateStatus.Authenticated);
        m.RazorpayCustomerId.Should().Be("cust_1");
        m.AuthType.Should().Be("upi_autopay");
        _mandates.Verify(rr => rr.UpdateAsync(m, It.IsAny<byte[]>(), default), Times.Once);
    }

    // ── subscription.activated ────────────────────────────────────────────────

    [Fact]
    public async Task Activated_transitions_authenticated_to_active()
    {
        var m = Mandate(MandateStatus.Authenticated);
        var chargeAt = new DateTimeOffset(2026, 5, 1, 0, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds();
        var (env, p) = BuildSubscriptionEnvelope("subscription.activated", "sub_1",
            new { current_start = chargeAt - 86400, charge_at = chargeAt });
        _mandates.Setup(r => r.GetByRazorpaySubscriptionIdAsync("sub_1", default)).ReturnsAsync(m);
        var h = new SubscriptionActivatedHandler(_uow.Object, NullLogger<SubscriptionActivatedHandler>.Instance);

        var r = await h.HandleAsync(NewRecord("subscription.activated"), env, p, default);

        r.Outcome.Should().Be(HandlerOutcome.Processed);
        m.Status.Should().Be(MandateStatus.Active);
        m.NextDebitDate.Should().Be(new DateOnly(2026, 5, 1));
    }

    [Fact]
    public async Task Activated_skips_when_already_active()
    {
        var m = Mandate(MandateStatus.Active);
        var (env, p) = BuildSubscriptionEnvelope("subscription.activated", "sub_1");
        _mandates.Setup(r => r.GetByRazorpaySubscriptionIdAsync("sub_1", default)).ReturnsAsync(m);
        var h = new SubscriptionActivatedHandler(_uow.Object, NullLogger<SubscriptionActivatedHandler>.Instance);

        var r = await h.HandleAsync(NewRecord("subscription.activated"), env, p, default);
        r.Outcome.Should().Be(HandlerOutcome.Skipped);
    }

    [Fact]
    public async Task Activated_skips_out_of_order_event()
    {
        var m = Mandate(MandateStatus.Created);
        var (env, p) = BuildSubscriptionEnvelope("subscription.activated", "sub_1");
        _mandates.Setup(r => r.GetByRazorpaySubscriptionIdAsync("sub_1", default)).ReturnsAsync(m);
        var h = new SubscriptionActivatedHandler(_uow.Object, NullLogger<SubscriptionActivatedHandler>.Instance);

        var r = await h.HandleAsync(NewRecord("subscription.activated"), env, p, default);
        r.Outcome.Should().Be(HandlerOutcome.Skipped);
        r.SkipReason.Should().Contain("out-of-order");
    }

    // ── subscription.halted ───────────────────────────────────────────────────

    [Fact]
    public async Task Halted_cancels_active_mandate()
    {
        var m = Mandate(MandateStatus.Active);
        var (env, p) = BuildSubscriptionEnvelope("subscription.halted", "sub_1");
        _mandates.Setup(r => r.GetByRazorpaySubscriptionIdAsync("sub_1", default)).ReturnsAsync(m);
        var h = new SubscriptionHaltedHandler(_uow.Object, NullLogger<SubscriptionHaltedHandler>.Instance);

        var r = await h.HandleAsync(NewRecord("subscription.halted"), env, p, default);

        r.Outcome.Should().Be(HandlerOutcome.Processed);
        m.Status.Should().Be(MandateStatus.Cancelled);
        m.CancellationReason.Should().Contain("halted");
    }

    [Fact]
    public async Task Halted_idempotent_when_already_terminal()
    {
        var m = Mandate(MandateStatus.Cancelled);
        var (env, p) = BuildSubscriptionEnvelope("subscription.halted", "sub_1");
        _mandates.Setup(r => r.GetByRazorpaySubscriptionIdAsync("sub_1", default)).ReturnsAsync(m);
        var h = new SubscriptionHaltedHandler(_uow.Object, NullLogger<SubscriptionHaltedHandler>.Instance);

        var r = await h.HandleAsync(NewRecord("subscription.halted"), env, p, default);
        r.Outcome.Should().Be(HandlerOutcome.Skipped);
    }

    // ── subscription.cancelled ────────────────────────────────────────────────

    [Fact]
    public async Task Cancelled_transitions_active_to_cancelled()
    {
        var m = Mandate(MandateStatus.Active);
        var (env, p) = BuildSubscriptionEnvelope("subscription.cancelled", "sub_1");
        _mandates.Setup(r => r.GetByRazorpaySubscriptionIdAsync("sub_1", default)).ReturnsAsync(m);
        var h = new SubscriptionCancelledHandler(_uow.Object, NullLogger<SubscriptionCancelledHandler>.Instance);

        var r = await h.HandleAsync(NewRecord("subscription.cancelled"), env, p, default);

        r.Outcome.Should().Be(HandlerOutcome.Processed);
        m.Status.Should().Be(MandateStatus.Cancelled);
    }

    [Fact]
    public async Task Cancelled_idempotent_replay()
    {
        var m = Mandate(MandateStatus.Cancelled);
        var (env, p) = BuildSubscriptionEnvelope("subscription.cancelled", "sub_1");
        _mandates.Setup(r => r.GetByRazorpaySubscriptionIdAsync("sub_1", default)).ReturnsAsync(m);
        var h = new SubscriptionCancelledHandler(_uow.Object, NullLogger<SubscriptionCancelledHandler>.Instance);

        var r = await h.HandleAsync(NewRecord("subscription.cancelled"), env, p, default);
        r.Outcome.Should().Be(HandlerOutcome.Skipped);
    }

    // ── subscription.completed ────────────────────────────────────────────────

    [Fact]
    public async Task Completed_expires_active_mandate()
    {
        var m = Mandate(MandateStatus.Active);
        var (env, p) = BuildSubscriptionEnvelope("subscription.completed", "sub_1");
        _mandates.Setup(r => r.GetByRazorpaySubscriptionIdAsync("sub_1", default)).ReturnsAsync(m);
        var h = new SubscriptionCompletedHandler(_uow.Object, NullLogger<SubscriptionCompletedHandler>.Instance);

        var r = await h.HandleAsync(NewRecord("subscription.completed"), env, p, default);

        r.Outcome.Should().Be(HandlerOutcome.Processed);
        m.Status.Should().Be(MandateStatus.Expired);
    }

    [Fact]
    public async Task Completed_expires_paused_mandate()
    {
        var m = Mandate(MandateStatus.Paused);
        var (env, p) = BuildSubscriptionEnvelope("subscription.completed", "sub_1");
        _mandates.Setup(r => r.GetByRazorpaySubscriptionIdAsync("sub_1", default)).ReturnsAsync(m);
        var h = new SubscriptionCompletedHandler(_uow.Object, NullLogger<SubscriptionCompletedHandler>.Instance);

        var r = await h.HandleAsync(NewRecord("subscription.completed"), env, p, default);
        r.Outcome.Should().Be(HandlerOutcome.Processed);
        m.Status.Should().Be(MandateStatus.Expired);
    }

    [Fact]
    public async Task Completed_skips_when_already_expired()
    {
        var m = Mandate(MandateStatus.Expired);
        var (env, p) = BuildSubscriptionEnvelope("subscription.completed", "sub_1");
        _mandates.Setup(r => r.GetByRazorpaySubscriptionIdAsync("sub_1", default)).ReturnsAsync(m);
        var h = new SubscriptionCompletedHandler(_uow.Object, NullLogger<SubscriptionCompletedHandler>.Instance);

        var r = await h.HandleAsync(NewRecord("subscription.completed"), env, p, default);
        r.Outcome.Should().Be(HandlerOutcome.Skipped);
    }

    // ── subscription.paused ───────────────────────────────────────────────────

    [Fact]
    public async Task Paused_transitions_active_to_paused()
    {
        var m = Mandate(MandateStatus.Active);
        var (env, p) = BuildSubscriptionEnvelope("subscription.paused", "sub_1");
        _mandates.Setup(r => r.GetByRazorpaySubscriptionIdAsync("sub_1", default)).ReturnsAsync(m);
        var h = new SubscriptionPausedHandler(_uow.Object, NullLogger<SubscriptionPausedHandler>.Instance);

        var r = await h.HandleAsync(NewRecord("subscription.paused"), env, p, default);
        r.Outcome.Should().Be(HandlerOutcome.Processed);
        m.Status.Should().Be(MandateStatus.Paused);
    }

    [Fact]
    public async Task Paused_idempotent_replay()
    {
        var m = Mandate(MandateStatus.Paused);
        var (env, p) = BuildSubscriptionEnvelope("subscription.paused", "sub_1");
        _mandates.Setup(r => r.GetByRazorpaySubscriptionIdAsync("sub_1", default)).ReturnsAsync(m);
        var h = new SubscriptionPausedHandler(_uow.Object, NullLogger<SubscriptionPausedHandler>.Instance);

        var r = await h.HandleAsync(NewRecord("subscription.paused"), env, p, default);
        r.Outcome.Should().Be(HandlerOutcome.Skipped);
    }

    // ── subscription.resumed ──────────────────────────────────────────────────

    [Fact]
    public async Task Resumed_transitions_paused_to_active()
    {
        var m = Mandate(MandateStatus.Paused);
        var chargeAt = new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds();
        var (env, p) = BuildSubscriptionEnvelope("subscription.resumed", "sub_1",
            new { charge_at = chargeAt });
        _mandates.Setup(r => r.GetByRazorpaySubscriptionIdAsync("sub_1", default)).ReturnsAsync(m);
        var h = new SubscriptionResumedHandler(_uow.Object, NullLogger<SubscriptionResumedHandler>.Instance);

        var r = await h.HandleAsync(NewRecord("subscription.resumed"), env, p, default);

        r.Outcome.Should().Be(HandlerOutcome.Processed);
        m.Status.Should().Be(MandateStatus.Active);
        m.NextDebitDate.Should().Be(new DateOnly(2026, 6, 1));
    }

    [Fact]
    public async Task Resumed_idempotent_replay()
    {
        var m = Mandate(MandateStatus.Active);
        var (env, p) = BuildSubscriptionEnvelope("subscription.resumed", "sub_1");
        _mandates.Setup(r => r.GetByRazorpaySubscriptionIdAsync("sub_1", default)).ReturnsAsync(m);
        var h = new SubscriptionResumedHandler(_uow.Object, NullLogger<SubscriptionResumedHandler>.Instance);

        var r = await h.HandleAsync(NewRecord("subscription.resumed"), env, p, default);
        r.Outcome.Should().Be(HandlerOutcome.Skipped);
    }

    [Fact]
    public async Task Resumed_skips_out_of_order_when_not_paused()
    {
        var m = Mandate(MandateStatus.Cancelled);
        var (env, p) = BuildSubscriptionEnvelope("subscription.resumed", "sub_1");
        _mandates.Setup(r => r.GetByRazorpaySubscriptionIdAsync("sub_1", default)).ReturnsAsync(m);
        var h = new SubscriptionResumedHandler(_uow.Object, NullLogger<SubscriptionResumedHandler>.Instance);

        var r = await h.HandleAsync(NewRecord("subscription.resumed"), env, p, default);
        r.Outcome.Should().Be(HandlerOutcome.Skipped);
    }

    // ── subscription.charged smoke (delegates to resolver) ────────────────────

    [Fact]
    public async Task Charged_skips_when_payment_entity_missing()
    {
        var raw = JsonSerializer.Serialize(new
        {
            id = "evt_test", entity = "event", @event = "subscription.charged",
            contains = new[] { "subscription" },
            payload = new { subscription = new { entity = new { id = "sub_1" } } },
        });
        var doc = JsonDocument.Parse(raw);
        var env = global::VelocityCredit.Infrastructure.Services.Razorpay.WebhookDispatcher
            .ParseEnvelope(doc.RootElement, raw, "sig");
        var resolver = new Mock<IRecurringChargePaymentResolver>();
        var h = new SubscriptionChargedHandler(resolver.Object, NullLogger<SubscriptionChargedHandler>.Instance);

        var r = await h.HandleAsync(NewRecord("subscription.charged"), env, env.TryGetEntity("subscription"), default);

        r.Outcome.Should().Be(HandlerOutcome.Skipped);
        r.SkipReason.Should().Contain("payment entity");
        resolver.Verify(rr => rr.ResolveAsync(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<long>(),
            It.IsAny<DateTime>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Charged_delegates_to_resolver_and_processes()
    {
        var raw = JsonSerializer.Serialize(new
        {
            id = "evt_test", entity = "event", @event = "subscription.charged",
            contains = new[] { "payment", "subscription" },
            payload = new
            {
                subscription = new { entity = new { id = "sub_1" } },
                payment = new
                {
                    entity = new
                    {
                        id = "pay_x",
                        order_id = (string?)null,
                        amount = 500_000L,
                        method = "upi",
                        subscription_id = "sub_1",
                        created_at = new DateTimeOffset(2026, 5, 15, 0, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds(),
                    }
                }
            },
        });
        var doc = JsonDocument.Parse(raw);
        var env = global::VelocityCredit.Infrastructure.Services.Razorpay.WebhookDispatcher
            .ParseEnvelope(doc.RootElement, raw, "sig");
        var p = new Payment { Id = Guid.NewGuid() };
        var resolver = new Mock<IRecurringChargePaymentResolver>();
        resolver.Setup(rr => rr.ResolveAsync("sub_1", "pay_x", 500_000L, It.IsAny<DateTime>(), "upi", default))
            .ReturnsAsync(new RecurringChargeResolution(p, AlreadyExisted: false));

        var h = new SubscriptionChargedHandler(resolver.Object, NullLogger<SubscriptionChargedHandler>.Instance);
        var r = await h.HandleAsync(NewRecord("subscription.charged"), env, env.TryGetEntity("subscription"), default);

        r.Outcome.Should().Be(HandlerOutcome.Processed);
        r.RelatedEntityId.Should().Be(p.Id);
    }

    [Fact]
    public async Task Charged_marks_skipped_on_idempotent_replay()
    {
        var raw = JsonSerializer.Serialize(new
        {
            id = "evt_test", entity = "event", @event = "subscription.charged",
            contains = new[] { "payment", "subscription" },
            payload = new
            {
                subscription = new { entity = new { id = "sub_1" } },
                payment = new
                {
                    entity = new { id = "pay_x", amount = 500_000L, subscription_id = "sub_1", method = "upi" }
                }
            },
        });
        var doc = JsonDocument.Parse(raw);
        var env = global::VelocityCredit.Infrastructure.Services.Razorpay.WebhookDispatcher
            .ParseEnvelope(doc.RootElement, raw, "sig");
        var p = new Payment { Id = Guid.NewGuid() };
        var resolver = new Mock<IRecurringChargePaymentResolver>();
        resolver.Setup(rr => rr.ResolveAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<long>(),
                It.IsAny<DateTime>(), It.IsAny<string?>(), default))
            .ReturnsAsync(new RecurringChargeResolution(p, AlreadyExisted: true));

        var h = new SubscriptionChargedHandler(resolver.Object, NullLogger<SubscriptionChargedHandler>.Instance);
        var r = await h.HandleAsync(NewRecord("subscription.charged"), env, env.TryGetEntity("subscription"), default);

        r.Outcome.Should().Be(HandlerOutcome.Skipped);
        r.SkipReason.Should().Contain("already booked");
    }

    [Fact]
    public async Task Charged_propagates_unknown_mandate_exception()
    {
        var raw = JsonSerializer.Serialize(new
        {
            id = "evt_test", entity = "event", @event = "subscription.charged",
            contains = new[] { "payment", "subscription" },
            payload = new
            {
                subscription = new { entity = new { id = "sub_404" } },
                payment = new
                {
                    entity = new { id = "pay_x", amount = 500_000L, subscription_id = "sub_404", method = "upi" }
                }
            },
        });
        var doc = JsonDocument.Parse(raw);
        var env = global::VelocityCredit.Infrastructure.Services.Razorpay.WebhookDispatcher
            .ParseEnvelope(doc.RootElement, raw, "sig");
        var resolver = new Mock<IRecurringChargePaymentResolver>();
        resolver.Setup(rr => rr.ResolveAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<long>(),
                It.IsAny<DateTime>(), It.IsAny<string?>(), default))
            .ThrowsAsync(new RecurringChargeForUnknownMandateException("unknown"));

        var h = new SubscriptionChargedHandler(resolver.Object, NullLogger<SubscriptionChargedHandler>.Instance);

        var act = async () => await h.HandleAsync(NewRecord("subscription.charged"), env, env.TryGetEntity("subscription"), default);
        await act.Should().ThrowAsync<RecurringChargeForUnknownMandateException>();
    }
}
