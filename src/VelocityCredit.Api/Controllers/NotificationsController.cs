using VelocityCredit.Api.Authorization;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Notifications.Queries;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Notifications;
using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace VelocityCredit.Api.Controllers;

/// <summary>
/// In-app notification endpoints.
/// Covers notification listing and unread count for the current user.
/// All endpoints require authentication; ownership is enforced in the CQRS handlers.
/// </summary>
[ApiController]
[Route("api/v{version:apiVersion}/notifications")]
[ApiVersion("1.0")]
[Authorize(Policy = PolicyNames.Notifications.ViewOwn)]
[Produces("application/json")]
public partial class NotificationsController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ILogger<NotificationsController> _logger;

    public NotificationsController(IMediator mediator, ILogger<NotificationsController> logger)
    {
        _mediator = mediator;
        _logger = logger;
    }

    /// <summary>
    /// Returns a paged list of the current user's in-app notifications.
    /// </summary>
    /// <param name="page">Page number (1-based, default 1).</param>
    /// <param name="pageSize">Page size (default 20, max 100).</param>
    /// <response code="200">Paged list of notifications.</response>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<PagedNotificationResult>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetNotifications(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        LogGettingNotifications(page, pageSize);

        var query = new GetNotificationsQuery(page, pageSize);
        var result = await _mediator.Send(query, cancellationToken);

        return ToActionResult(result, "Notifications retrieved");
    }

    /// <summary>
    /// Returns the count of unread in-app notifications for the current user.
    /// </summary>
    /// <response code="200">Unread notification count.</response>
    [HttpGet("unread-count")]
    [ProducesResponseType(typeof(ApiResponse<UnreadCountDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetUnreadCount(CancellationToken cancellationToken)
    {
        LogGettingUnreadCount();

        var result = await _mediator.Send(new GetUnreadNotificationCountQuery(), cancellationToken);

        return ToActionResult(result, "Unread count retrieved");
    }

    #region Helpers

    private IActionResult ToActionResult<T>(Result<T> result, string successMessage)
    {
        if (result.IsSuccess)
            return Ok(ApiResponse<T>.Ok(result.Value!, successMessage));

        if (result.Error!.Contains("not found", StringComparison.OrdinalIgnoreCase))
            return NotFound(ApiResponse<object>.Fail(result.Error!));

        return BadRequest(ApiResponse<object>.Fail(result.Error!));
    }

    #endregion

    #region Logging

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Getting notifications page {Page}, size {PageSize}")]
    private partial void LogGettingNotifications(int page, int pageSize);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Getting unread notification count for current user")]
    private partial void LogGettingUnreadCount();

    #endregion
}
