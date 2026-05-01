using System.Net;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Domain.ValueObjects;
using VelocityCredit.Infrastructure.Options;
using VelocityCredit.Infrastructure.Persistence;
using VelocityCredit.Infrastructure.Services.Razorpay;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.Services.Razorpay;

/// <summary>
/// Behavioural tests for <see cref="WebhookDispatcher"/> covering every branch
/// in Phase 02 §10.1: signature/IP gating, idempotency, no-handler skip,
/// handler success / skip / exception, malformed body, audit-row persistence.
/// </summary>
public class WebhookDispatcherTests : IDisposable
{
    private readonly ApplicationDbContext _db;
    private readonly Mock<IRazorpayService> _razorpay = new();
    private readonly FakeTimeProvider _time = new();
    private readonly RazorpayOptions _options = new()
    {
        Mode = RazorpayMode.Sandbox,
        KeyId = "rzp_test_x",
        KeySecret = "ks",
        WebhookSecret = "wh",
        BaseUrl = "https://api.razorpay.com/v1/",
    };

    public WebhookDispatcherTests()
    {
        var dbOptions = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _db = new ApplicationDbContext(dbOptions, new StubCurrentUser(), _time);

        _razorpay.SetupGet(r => r.Mode).Returns(RazorpayMode.Sandbox);
        _razorpay.Setup(r => r.VerifyWebhookSignature(It.IsAny<string>(), It.IsAny<string>()))
            .Returns(true);
    }

    public void Dispose() => _db.Dispose();

    private WebhookDispatcher Build(params IWebhookEventHandler[] handlers) =>
        new(_razorpay.Object, _db, handlers,
            Options.Create(_options), _time, NullLogger<WebhookDispatcher>.Instance);

    private static string Body(string id, string evt) => JsonSerializer.Serialize(new
    {
        id,
        entity = "event",
        account_id = "acc_test",
        @event = evt,
        contains = new[] { "payment" },
        payload = new { payment = new { entity = new { id = "pay_x", order_id = "order_x" } } },
        created_at = 1700000000L,
    });

    [Fact]
    public async Task Rejects_invalid_signature()
    {
        _razorpay.Setup(r => r.VerifyWebhookSignature(It.IsAny<string>(), It.IsAny<string>()))
            .Returns(false);
        var d = Build();

        var r = await d.DispatchAsync(Body("evt_1", "payment.captured"), "sig", null, default);

        r.IsFailure.Should().BeTrue();
        r.Error.Should().Contain("signature");
        (await _db.WebhookEvents.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Rejects_missing_signature_header()
    {
        var d = Build();
        var r = await d.DispatchAsync(Body("e", "payment.captured"), "  ", null, default);
        r.IsFailure.Should().BeTrue();
        r.Error.Should().Contain("X-Razorpay-Signature");
    }

    [Fact]
    public async Task Rejects_empty_body()
    {
        var d = Build();
        var r = await d.DispatchAsync("", "sig", null, default);
        r.IsFailure.Should().BeTrue();
    }

    [Fact]
    public async Task Rejects_malformed_json()
    {
        var d = Build();
        var r = await d.DispatchAsync("{not-json", "sig", null, default);
        r.IsFailure.Should().BeTrue();
        r.Error.Should().Contain("Malformed");
    }

    [Fact]
    public async Task Rejects_missing_top_level_id()
    {
        var d = Build();
        var body = JsonSerializer.Serialize(new { @event = "payment.captured" });
        var r = await d.DispatchAsync(body, "sig", null, default);
        r.IsFailure.Should().BeTrue();
        r.Error.Should().Contain("'id'");
    }

    [Fact]
    public async Task Skips_when_no_handler_registered()
    {
        var d = Build(); // no handlers
        var r = await d.DispatchAsync(Body("evt_1", "payment.captured"), "sig", null, default);
        r.IsSuccess.Should().BeTrue();

        var saved = await _db.WebhookEvents.SingleAsync();
        saved.Status.Should().Be(WebhookEventStatus.Skipped);
        saved.LastError.Should().Contain("No handler registered");
        saved.AttemptCount.Should().Be(1);
    }

    [Fact]
    public async Task Dispatches_to_matching_handler_and_marks_processed()
    {
        var entityId = Guid.NewGuid();
        var handler = new RecordingHandler("payment.captured",
            ctx => HandlerResult.Processed("Payment", entityId));
        var d = Build(handler);

        var r = await d.DispatchAsync(Body("evt_2", "payment.captured"), "sig", null, default);

        r.IsSuccess.Should().BeTrue();
        handler.Calls.Should().Be(1);
        var saved = await _db.WebhookEvents.SingleAsync();
        saved.Status.Should().Be(WebhookEventStatus.Processed);
        saved.RelatedEntityType.Should().Be("Payment");
        saved.RelatedEntityId.Should().Be(entityId);
        saved.ProcessedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task Idempotent_redelivery_returns_success_without_double_dispatch()
    {
        var handler = new RecordingHandler("payment.captured", _ => HandlerResult.Processed());
        var d = Build(handler);

        await d.DispatchAsync(Body("evt_dup", "payment.captured"), "sig", null, default);
        // Need a second dispatcher instance that shares the same DB but a fresh
        // change tracker — production gives each request its own scope.
        var d2 = Build(handler);
        var r2 = await d2.DispatchAsync(Body("evt_dup", "payment.captured"), "sig", null, default);

        r2.IsSuccess.Should().BeTrue();
        handler.Calls.Should().Be(1, "second delivery is a duplicate and must short-circuit");
        (await _db.WebhookEvents.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Handler_returning_skipped_persists_skipped_status()
    {
        var handler = new RecordingHandler("payment.captured",
            _ => HandlerResult.Skipped("Out of order"));
        var d = Build(handler);

        await d.DispatchAsync(Body("evt_skip", "payment.captured"), "sig", null, default);

        var saved = await _db.WebhookEvents.SingleAsync();
        saved.Status.Should().Be(WebhookEventStatus.Skipped);
        saved.LastError.Should().Contain("Out of order");
    }

    [Fact]
    public async Task Handler_throwing_marks_failed_and_returns_success_to_razorpay()
    {
        var handler = new RecordingHandler("payment.captured",
            _ => throw new InvalidOperationException("kaboom"));
        var d = Build(handler);

        var r = await d.DispatchAsync(Body("evt_fail", "payment.captured"), "sig", null, default);

        r.IsSuccess.Should().BeTrue("a 200 ack stops Razorpay from retrying — admin retries via inbox");
        var saved = await _db.WebhookEvents.SingleAsync();
        saved.Status.Should().Be(WebhookEventStatus.Failed);
        saved.LastError.Should().Contain("kaboom");
        saved.AttemptCount.Should().Be(1);
    }

    [Fact]
    public async Task OperationCanceled_propagates()
    {
        var handler = new RecordingHandler("payment.captured",
            _ => throw new OperationCanceledException());
        var d = Build(handler);
        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            d.DispatchAsync(Body("evt_x", "payment.captured"), "sig", null, default));
    }

    [Fact]
    public async Task Live_mode_rejects_disallowed_ip()
    {
        _options.Mode = RazorpayMode.Live;
        _options.WebhookIpAllowList = ["52.66.241.18"];
        var handler = new RecordingHandler("payment.captured", _ => HandlerResult.Processed());
        var d = Build(handler);

        var r = await d.DispatchAsync(Body("e", "payment.captured"), "sig", "1.2.3.4", default);

        r.IsFailure.Should().BeTrue();
        r.Error.Should().Contain("allow-list");
        (await _db.WebhookEvents.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Live_mode_accepts_allow_listed_ip()
    {
        _options.Mode = RazorpayMode.Live;
        _options.WebhookIpAllowList = ["52.66.241.18"];
        var handler = new RecordingHandler("payment.captured", _ => HandlerResult.Processed());
        var d = Build(handler);

        var r = await d.DispatchAsync(Body("e2", "payment.captured"), "sig", "52.66.241.18", default);

        r.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Live_mode_accepts_cidr_match()
    {
        _options.Mode = RazorpayMode.Live;
        _options.WebhookIpAllowList = ["52.66.0.0/16"];
        var handler = new RecordingHandler("payment.captured", _ => HandlerResult.Processed());
        var d = Build(handler);

        var r = await d.DispatchAsync(Body("e3", "payment.captured"), "sig", "52.66.5.42", default);
        r.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Live_mode_rejects_loopback_ip()
    {
        _options.Mode = RazorpayMode.Live;
        _options.WebhookIpAllowList = ["52.66.0.0/16"];
        var d = Build();
        var r = await d.DispatchAsync(Body("e4", "payment.captured"), "sig", "127.0.0.1", default);
        r.IsFailure.Should().BeTrue();
    }

    [Fact]
    public async Task Live_mode_strips_ipv6_mapped_prefix()
    {
        _options.Mode = RazorpayMode.Live;
        _options.WebhookIpAllowList = ["52.66.241.18"];
        var handler = new RecordingHandler("payment.captured", _ => HandlerResult.Processed());
        var d = Build(handler);

        var r = await d.DispatchAsync(Body("e5", "payment.captured"), "sig", "::ffff:52.66.241.18", default);
        r.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Construction_fails_for_duplicate_event_types()
    {
        var act = () => Build(
            new RecordingHandler("payment.captured", _ => HandlerResult.Processed()),
            new RecordingHandler("payment.captured", _ => HandlerResult.Processed()));
        act.Should().Throw<InvalidOperationException>().WithMessage("*registered for 'payment.captured'*");
    }

    [Fact]
    public void Construction_fails_for_blank_event_type()
    {
        var act = () => Build(new RecordingHandler("", _ => HandlerResult.Processed()));
        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void TryMatchCidr_handles_invalid_input()
    {
        WebhookDispatcher.TryMatchCidr("not-a-cidr", "1.2.3.4").Should().BeFalse();
        WebhookDispatcher.TryMatchCidr("1.2.3.4/33", "1.2.3.4").Should().BeFalse();
        WebhookDispatcher.TryMatchCidr("1.2.3.4/24", "garbage").Should().BeFalse();
        WebhookDispatcher.TryMatchCidr("::1/128", "1.2.3.4").Should().BeFalse();
    }

    // ── RetryAsync (Phase 02 §10.5) ──────────────────────────────────────────

    [Fact]
    public async Task Retry_returns_failure_for_unknown_id()
    {
        var d = Build();
        var r = await d.RetryAsync(Guid.NewGuid(), default);
        r.IsFailure.Should().BeTrue();
        r.Error.Should().Contain("not found");
    }

    [Fact]
    public async Task Retry_rejects_when_event_is_not_failed()
    {
        var record = WebhookEvent.Receive("e1", "payment.captured", null, Body("e1", "payment.captured"), "sig", _time.UtcNow);
        await _db.WebhookEvents.AddAsync(record);
        await _db.SaveChangesAsync();

        var d = Build();
        var r = await d.RetryAsync(record.Id, default);
        r.IsFailure.Should().BeTrue();
        r.Error.Should().Contain("Received");
    }

    [Fact]
    public async Task Retry_processes_successfully_when_handler_returns_processed()
    {
        var raw = Body("e1", "payment.captured");
        var record = WebhookEvent.Receive("e1", "payment.captured", null, raw, "sig", _time.UtcNow);
        record.MarkDispatched();
        record.MarkFailed("first attempt boom", _time.UtcNow);
        await _db.WebhookEvents.AddAsync(record);
        await _db.SaveChangesAsync();

        var paymentId = Guid.NewGuid();
        var handler = new RecordingHandler("payment.captured",
            _ => HandlerResult.Processed("Payment", paymentId));
        var d = Build(handler);

        var r = await d.RetryAsync(record.Id, default);
        r.IsSuccess.Should().BeTrue();

        var reloaded = await _db.WebhookEvents.AsNoTracking().FirstAsync(e => e.Id == record.Id);
        reloaded.Status.Should().Be(WebhookEventStatus.Processed);
        reloaded.RelatedEntityId.Should().Be(paymentId);
        reloaded.AttemptCount.Should().Be(2); // 1 from original Dispatched, +1 from retry
        handler.Calls.Should().Be(1);
    }

    [Fact]
    public async Task Retry_marks_failed_when_handler_throws_again()
    {
        var raw = Body("e2", "payment.captured");
        var record = WebhookEvent.Receive("e2", "payment.captured", null, raw, "sig", _time.UtcNow);
        record.MarkDispatched();
        record.MarkFailed("first attempt boom", _time.UtcNow);
        await _db.WebhookEvents.AddAsync(record);
        await _db.SaveChangesAsync();

        var handler = new RecordingHandler("payment.captured",
            _ => throw new InvalidOperationException("still broken"));
        var d = Build(handler);

        var r = await d.RetryAsync(record.Id, default);
        r.IsFailure.Should().BeTrue();
        r.Error.Should().Contain("still broken");

        var reloaded = await _db.WebhookEvents.AsNoTracking().FirstAsync(e => e.Id == record.Id);
        reloaded.Status.Should().Be(WebhookEventStatus.Failed);
        reloaded.LastError.Should().Contain("still broken");
    }

    [Fact]
    public async Task Retry_skips_when_no_handler_registered()
    {
        var raw = Body("e3", "subscription.charged");
        var record = WebhookEvent.Receive("e3", "subscription.charged", null, raw, "sig", _time.UtcNow);
        record.MarkDispatched();
        record.MarkFailed("first boom", _time.UtcNow);
        await _db.WebhookEvents.AddAsync(record);
        await _db.SaveChangesAsync();

        var d = Build(); // no handlers

        var r = await d.RetryAsync(record.Id, default);
        r.IsSuccess.Should().BeTrue();

        var reloaded = await _db.WebhookEvents.AsNoTracking().FirstAsync(e => e.Id == record.Id);
        reloaded.Status.Should().Be(WebhookEventStatus.Skipped);
    }

    // ── Test fakes ────────────────────────────────────────────────────────────

    private sealed class RecordingHandler : IWebhookEventHandler
    {
        private readonly Func<RazorpayEventEnvelope, HandlerResult> _impl;
        public string EventType { get; }
        public int Calls { get; private set; }

        public RecordingHandler(string eventType, Func<RazorpayEventEnvelope, HandlerResult> impl)
        {
            EventType = eventType;
            _impl = impl;
        }

        public Task<HandlerResult> HandleAsync(
            WebhookEvent record, RazorpayEventEnvelope envelope,
            JsonElement payload, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult(_impl(envelope));
        }
    }

    private sealed class FakeTimeProvider : ITimeProvider
    {
        public DateTime UtcNow { get; set; } = new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc);
    }

    private sealed class StubCurrentUser : ICurrentUser
    {
        public string? UserId => "system";
        public bool IsAuthenticated => true;
        public bool IsInRole(string role) => false;
        public bool HasAnyRole(params string[] roles) => false;
        public IEnumerable<string> GetRoles() => [];
    }
}
