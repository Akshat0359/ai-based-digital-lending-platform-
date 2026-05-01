using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Repositories.Admin;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Payments.Commands;
using VelocityCredit.Application.Payments.Handlers;
using VelocityCredit.Application.Payments.Queries;
using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.Enums;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Payments.Handlers;

/// <summary>Tests for admin webhook commands & queries (Phase 02 §10.5).</summary>
public class WebhookEventAdminHandlerTests
{
    private readonly Mock<IUnitOfWork> _uow = new();
    private readonly Mock<IWebhookEventRepository> _webhooks = new();
    private readonly Mock<IWebhookDispatcher> _dispatcher = new();
    private readonly Mock<ICurrentUser> _user = new();

    public WebhookEventAdminHandlerTests()
    {
        _uow.SetupGet(u => u.WebhookEvents).Returns(_webhooks.Object);
        _user.SetupGet(c => c.UserId).Returns(Guid.NewGuid().ToString());
    }

    private static WebhookEvent FailedRecord()
    {
        var e = WebhookEvent.Receive(
            "evt_1", "payment.captured", "acc_1", "{}", "sig", DateTime.UtcNow);
        e.MarkDispatched();
        e.MarkFailed("boom", DateTime.UtcNow);
        return e;
    }

    // ── Retry ────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Retry_delegates_to_dispatcher()
    {
        var id = Guid.NewGuid();
        _dispatcher.Setup(d => d.RetryAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        var sut = new RetryWebhookEventCommandHandler(
            _dispatcher.Object, _user.Object,
            NullLogger<RetryWebhookEventCommandHandler>.Instance);

        var r = await sut.Handle(new RetryWebhookEventCommand(id), default);
        r.IsSuccess.Should().BeTrue();
        _dispatcher.Verify(d => d.RetryAsync(id, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Retry_propagates_dispatcher_failure()
    {
        _dispatcher.Setup(d => d.RetryAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure("still failing"));

        var sut = new RetryWebhookEventCommandHandler(
            _dispatcher.Object, _user.Object,
            NullLogger<RetryWebhookEventCommandHandler>.Instance);
        var r = await sut.Handle(new RetryWebhookEventCommand(Guid.NewGuid()), default);
        r.IsSuccess.Should().BeFalse();
        r.Error.Should().Be("still failing");
    }

    // ── MarkResolved ─────────────────────────────────────────────────────────

    [Fact]
    public async Task Resolve_returns_failure_when_event_not_found()
    {
        _webhooks.Setup(w => w.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((WebhookEvent?)null);

        var sut = new MarkWebhookEventResolvedCommandHandler(
            _uow.Object, _user.Object,
            NullLogger<MarkWebhookEventResolvedCommandHandler>.Instance);

        var r = await sut.Handle(
            new MarkWebhookEventResolvedCommand(Guid.NewGuid(), "manual"), default);
        r.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task Resolve_marks_failed_event_as_skipped()
    {
        var record = FailedRecord();
        _webhooks.Setup(w => w.GetByIdAsync(record.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(record);

        var sut = new MarkWebhookEventResolvedCommandHandler(
            _uow.Object, _user.Object,
            NullLogger<MarkWebhookEventResolvedCommandHandler>.Instance);

        var r = await sut.Handle(
            new MarkWebhookEventResolvedCommand(record.Id, "audit"), default);

        r.IsSuccess.Should().BeTrue();
        record.Status.Should().Be(WebhookEventStatus.Skipped);
        _uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Resolve_blank_note_rejected()
    {
        var sut = new MarkWebhookEventResolvedCommandHandler(
            _uow.Object, _user.Object,
            NullLogger<MarkWebhookEventResolvedCommandHandler>.Instance);
        var r = await sut.Handle(
            new MarkWebhookEventResolvedCommand(Guid.NewGuid(), "   "), default);
        r.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task Resolve_returns_failure_when_already_processed()
    {
        var e = WebhookEvent.Receive("evt_2", "payment.captured", null, "{}", "sig", DateTime.UtcNow);
        e.MarkDispatched();
        e.MarkProcessed("Payment", Guid.NewGuid(), DateTime.UtcNow);
        _webhooks.Setup(w => w.GetByIdAsync(e.Id, It.IsAny<CancellationToken>())).ReturnsAsync(e);

        var sut = new MarkWebhookEventResolvedCommandHandler(
            _uow.Object, _user.Object,
            NullLogger<MarkWebhookEventResolvedCommandHandler>.Instance);
        var r = await sut.Handle(
            new MarkWebhookEventResolvedCommand(e.Id, "audit"), default);
        r.IsSuccess.Should().BeFalse();
    }

    // ── Queries ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task ListWebhookEvents_clamps_page_size_and_paginates()
    {
        _webhooks.Setup(r => r.ListAsync(
                It.IsAny<WebhookEventStatus?>(), It.IsAny<string?>(),
                It.IsAny<DateTime?>(), It.IsAny<DateTime?>(),
                1, 200, It.IsAny<CancellationToken>()))
            .ReturnsAsync((new List<WebhookEvent> { FailedRecord() }, 1));

        var sut = new ListWebhookEventsQueryHandler(
            _uow.Object, _user.Object,
            NullLogger<ListWebhookEventsQueryHandler>.Instance);

        // PageSize 9999 is clamped to 200; PageNumber -3 to 1
        var r = await sut.Handle(
            new ListWebhookEventsQuery(null, null, null, null, -3, 9999), default);

        r.IsSuccess.Should().BeTrue();
        r.Value!.PageNumber.Should().Be(1);
        r.Value.PageSize.Should().Be(200);
        r.Value.Items.Should().HaveCount(1);
    }

    [Fact]
    public async Task GetWebhookEventDetail_returns_failure_when_not_found()
    {
        _webhooks.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((WebhookEvent?)null);
        var sut = new GetWebhookEventDetailQueryHandler(
            _uow.Object, _user.Object,
            NullLogger<GetWebhookEventDetailQueryHandler>.Instance);
        var r = await sut.Handle(new GetWebhookEventDetailQuery(Guid.NewGuid()), default);
        r.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task GetWebhookEventDetail_maps_all_fields()
    {
        var record = FailedRecord();
        _webhooks.Setup(r => r.GetByIdAsync(record.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(record);

        var sut = new GetWebhookEventDetailQueryHandler(
            _uow.Object, _user.Object,
            NullLogger<GetWebhookEventDetailQueryHandler>.Instance);

        var r = await sut.Handle(new GetWebhookEventDetailQuery(record.Id), default);
        r.IsSuccess.Should().BeTrue();
        r.Value!.Id.Should().Be(record.Id);
        r.Value.RazorpayEventId.Should().Be("evt_1");
        r.Value.LastError.Should().Be("boom");
        r.Value.Status.Should().Be(WebhookEventStatus.Failed);
        r.Value.AccountId.Should().Be("acc_1");
    }
}
