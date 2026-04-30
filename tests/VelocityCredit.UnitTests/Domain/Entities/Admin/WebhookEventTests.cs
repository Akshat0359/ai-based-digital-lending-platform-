using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.Enums;
using FluentAssertions;
using Xunit;

namespace VelocityCredit.UnitTests.Domain.Entities.Admin;

[Trait("Category", "Unit")]
[Trait("Feature", "Razorpay")]
[Trait("Entity", "WebhookEvent")]
public class WebhookEventTests
{
    private const string SampleBody = "{\"id\":\"evt_abc\",\"event\":\"payment.captured\"}";
    private const string SampleSig = "abcd1234";

    // ── Receive ───────────────────────────────────────────────────────────────

    [Fact]
    public void Receive_WithValidArgs_BuildsEventInReceivedStatus()
    {
        var receivedAt = DateTime.UtcNow;
        var e = WebhookEvent.Receive(
            "evt_abc", "payment.captured", "acc_xyz", SampleBody, SampleSig, receivedAt);

        e.Status.Should().Be(WebhookEventStatus.Received);
        e.RazorpayEventId.Should().Be("evt_abc");
        e.EventType.Should().Be("payment.captured");
        e.AccountId.Should().Be("acc_xyz");
        e.RawBody.Should().Be(SampleBody);
        e.Signature.Should().Be(SampleSig);
        e.ReceivedAt.Should().Be(receivedAt);
        e.AttemptCount.Should().Be(0);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Receive_WithBlankRazorpayEventId_Throws(string? id)
    {
        var act = () => WebhookEvent.Receive(
            id!, "x", null, SampleBody, SampleSig, DateTime.UtcNow);
        act.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Receive_WithBlankEventType_Throws(string? eventType)
    {
        var act = () => WebhookEvent.Receive(
            "evt_x", eventType!, null, SampleBody, SampleSig, DateTime.UtcNow);
        act.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Receive_WithBlankRawBody_Throws(string? body)
    {
        var act = () => WebhookEvent.Receive(
            "evt_x", "x.y", null, body!, SampleSig, DateTime.UtcNow);
        act.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Receive_WithBlankSignature_Throws(string? sig)
    {
        var act = () => WebhookEvent.Receive(
            "evt_x", "x.y", null, SampleBody, sig!, DateTime.UtcNow);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Receive_WithBodyOver64KB_Throws()
    {
        var huge = new string('x', WebhookEvent.MaxRawBodyBytes + 1);
        var act = () => WebhookEvent.Receive(
            "evt_x", "x.y", null, huge, SampleSig, DateTime.UtcNow);
        act.Should().Throw<ArgumentException>().WithMessage("*exceeds maximum size*");
    }

    [Fact]
    public void Receive_WithBodyExactly64KB_Allowed()
    {
        var exact = new string('x', WebhookEvent.MaxRawBodyBytes);
        var act = () => WebhookEvent.Receive(
            "evt_x", "x.y", null, exact, SampleSig, DateTime.UtcNow);
        act.Should().NotThrow();
    }

    // ── MarkDispatched ────────────────────────────────────────────────────────

    [Fact]
    public void MarkDispatched_FromReceived_TransitionsAndIncrementsAttemptCount()
    {
        var e = ReceivedEvent();
        e.MarkDispatched();

        e.Status.Should().Be(WebhookEventStatus.Dispatched);
        e.AttemptCount.Should().Be(1);
    }

    [Fact]
    public void MarkDispatched_FromFailed_AllowedForRetry()
    {
        var e = ReceivedEvent();
        e.MarkDispatched();
        e.MarkFailed("boom", DateTime.UtcNow);

        e.MarkDispatched();
        e.Status.Should().Be(WebhookEventStatus.Dispatched);
        e.AttemptCount.Should().Be(2);
    }

    [Theory]
    [InlineData(WebhookEventStatus.Dispatched)]
    [InlineData(WebhookEventStatus.Processed)]
    [InlineData(WebhookEventStatus.Skipped)]
    public void MarkDispatched_FromInvalidStatus_Throws(WebhookEventStatus status)
    {
        var e = ReceivedEvent();
        e.Status = status;
        var act = () => e.MarkDispatched();
        act.Should().Throw<InvalidOperationException>();
    }

    // ── MarkProcessed ─────────────────────────────────────────────────────────

    [Fact]
    public void MarkProcessed_FromDispatched_TransitionsAndCapturesRelatedEntity()
    {
        var e = ReceivedEvent();
        e.MarkDispatched();
        var related = Guid.NewGuid();
        var processedAt = DateTime.UtcNow;

        e.MarkProcessed("Payment", related, processedAt);

        e.Status.Should().Be(WebhookEventStatus.Processed);
        e.RelatedEntityType.Should().Be("Payment");
        e.RelatedEntityId.Should().Be(related);
        e.ProcessedAt.Should().Be(processedAt);
        e.LastError.Should().BeNull();
    }

    [Fact]
    public void MarkProcessed_FromReceived_Throws()
    {
        var e = ReceivedEvent();
        var act = () => e.MarkProcessed(null, null, DateTime.UtcNow);
        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void MarkProcessed_ClearsLastErrorOnSuccess()
    {
        var e = ReceivedEvent();
        e.MarkDispatched();
        e.MarkFailed("first", DateTime.UtcNow);
        e.MarkDispatched();

        e.MarkProcessed(null, null, DateTime.UtcNow);
        e.LastError.Should().BeNull();
    }

    // ── MarkFailed ────────────────────────────────────────────────────────────

    [Fact]
    public void MarkFailed_FromDispatched_TransitionsAndStoresError()
    {
        var e = ReceivedEvent();
        e.MarkDispatched();
        e.MarkFailed("kaboom", DateTime.UtcNow);

        e.Status.Should().Be(WebhookEventStatus.Failed);
        e.LastError.Should().Be("kaboom");
    }

    [Fact]
    public void MarkFailed_TruncatesLongStackTrace()
    {
        var e = ReceivedEvent();
        e.MarkDispatched();
        var huge = new string('x', WebhookEvent.MaxLastErrorChars + 100);
        e.MarkFailed(huge, DateTime.UtcNow);

        e.LastError!.Length.Should().Be(WebhookEvent.MaxLastErrorChars);
    }

    [Fact]
    public void MarkFailed_FromNonDispatched_Throws()
    {
        var e = ReceivedEvent();
        var act = () => e.MarkFailed("boom", DateTime.UtcNow);
        act.Should().Throw<InvalidOperationException>();
    }

    // ── MarkSkipped ───────────────────────────────────────────────────────────

    [Theory]
    [InlineData(WebhookEventStatus.Received)]
    [InlineData(WebhookEventStatus.Dispatched)]
    [InlineData(WebhookEventStatus.Failed)]
    public void MarkSkipped_FromValidStatus_Transitions(WebhookEventStatus status)
    {
        var e = ReceivedEvent();
        e.Status = status;
        e.MarkSkipped("dup", DateTime.UtcNow);
        e.Status.Should().Be(WebhookEventStatus.Skipped);
        e.LastError.Should().Be("dup");
    }

    [Fact]
    public void MarkSkipped_Idempotent()
    {
        var e = ReceivedEvent();
        e.MarkSkipped("dup", DateTime.UtcNow);
        var act = () => e.MarkSkipped("dup again", DateTime.UtcNow);
        act.Should().NotThrow();
    }

    [Fact]
    public void MarkSkipped_AfterProcessed_Throws()
    {
        var e = ReceivedEvent();
        e.MarkDispatched();
        e.MarkProcessed(null, null, DateTime.UtcNow);
        var act = () => e.MarkSkipped("x", DateTime.UtcNow);
        act.Should().Throw<InvalidOperationException>();
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static WebhookEvent ReceivedEvent() =>
        WebhookEvent.Receive("evt_abc", "payment.captured", null, SampleBody, SampleSig, DateTime.UtcNow);
}
