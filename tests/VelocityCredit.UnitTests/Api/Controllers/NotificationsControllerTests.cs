using FluentAssertions;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using VelocityCredit.Api.Controllers;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Notifications.Queries;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Notifications;
using Xunit;

namespace VelocityCredit.UnitTests.Api.Controllers;

/// <summary>
/// Unit tests for <see cref="NotificationsController"/>.
/// Covers GetNotifications and GetUnreadCount.
/// </summary>
public sealed class NotificationsControllerTests
{
    private readonly Mock<IMediator> _mediator = new();
    private readonly Mock<ILogger<NotificationsController>> _logger = new();
    private readonly NotificationsController _sut;

    public NotificationsControllerTests()
    {
        _sut = new NotificationsController(_mediator.Object, _logger.Object);
    }

    // ── GetNotifications ──────────────────────────────────────────────────────

    [Fact]
    public async Task GetNotifications_Returns200WithPagedResult()
    {
        var paged = new PagedNotificationResult(
            [new NotificationDto { Id = Guid.NewGuid(), Body = "Your EMI is due" }], 1, 1, 20);

        _mediator.Setup(m => m.Send(It.IsAny<GetNotificationsQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<PagedNotificationResult>.Success(paged));

        var result = await _sut.GetNotifications(1, 20, CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
        var body = ok.Value.Should().BeOfType<ApiResponse<PagedNotificationResult>>().Subject;
        body.Success.Should().BeTrue();
        body.Data.Should().Be(paged);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-1, 1)]
    public async Task GetNotifications_ClampsPageNumber(int rawPage, int expectedPage)
    {
        GetNotificationsQuery? captured = null;
        _mediator.Setup(m => m.Send(It.IsAny<GetNotificationsQuery>(), It.IsAny<CancellationToken>()))
                 .Callback<IRequest<Result<PagedNotificationResult>>, CancellationToken>((q, _) =>
                     captured = (GetNotificationsQuery)q)
                 .ReturnsAsync(Result<PagedNotificationResult>.Success(
                     new PagedNotificationResult([], 0, 1, 20)));

        await _sut.GetNotifications(rawPage, 20, CancellationToken.None);

        captured!.PageNumber.Should().Be(expectedPage);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(500, 100)]
    public async Task GetNotifications_ClampsPageSize(int rawSize, int expectedSize)
    {
        GetNotificationsQuery? captured = null;
        _mediator.Setup(m => m.Send(It.IsAny<GetNotificationsQuery>(), It.IsAny<CancellationToken>()))
                 .Callback<IRequest<Result<PagedNotificationResult>>, CancellationToken>((q, _) =>
                     captured = (GetNotificationsQuery)q)
                 .ReturnsAsync(Result<PagedNotificationResult>.Success(
                     new PagedNotificationResult([], 0, 1, expectedSize)));

        await _sut.GetNotifications(1, rawSize, CancellationToken.None);

        captured!.PageSize.Should().Be(expectedSize);
    }

    // ── GetUnreadCount ────────────────────────────────────────────────────────

    [Fact]
    public async Task GetUnreadCount_Returns200WithCount()
    {
        var dto = new UnreadCountDto { Count = 5 };
        _mediator.Setup(m => m.Send(It.IsAny<GetUnreadNotificationCountQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<UnreadCountDto>.Success(dto));

        var result = await _sut.GetUnreadCount(CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
        var body = ok.Value.Should().BeOfType<ApiResponse<UnreadCountDto>>().Subject;
        body.Success.Should().BeTrue();
        body.Data.Should().Be(dto);
    }
}
