using VelocityCredit.AdminApi.Authorization;
using VelocityCredit.Application.Notifications.Queries;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Notifications;
using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace VelocityCredit.AdminApi.Controllers;

/// <summary>
/// Admin endpoints for notification management including viewing delivery status,
/// statistics, and retrying failed notifications.
/// Per-method authorization controls access to individual operations.
/// </summary>
[ApiController]
[Route("api/v{version:apiVersion}/admin/notifications")]
[ApiVersion("1.0")]
[Produces("application/json")]
public partial class AdminNotificationsController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ILogger<AdminNotificationsController> _logger;

    public AdminNotificationsController(IMediator mediator, ILogger<AdminNotificationsController> logger)
    {
        _mediator = mediator;
        _logger = logger;
    }

    // ── Queries ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Returns a paged list of notifications with optional filters.
    /// Requires: Administrator or Manager role.
    /// </summary>
    /// <param name="pageNumber">Page number (1-based).</param>
    /// <param name="pageSize">Page size (max 100).</param>
    /// <response code="200">Paged list of notifications.</response>
    /// <remarks>
    /// Uses the existing GetNotificationsQuery. In a full implementation,
    /// this would support admin-level filters (channel, status, userId).
    /// The current query is user-scoped; an admin override may be needed.
    /// </remarks>
    [HttpGet]
    [Authorize(Policy = AdminPolicyNames.Notifications.View)]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<NotificationDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListNotifications(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        pageNumber = Math.Max(1, pageNumber);
        pageSize = Math.Clamp(pageSize, 1, 100);

        LogListingNotifications(pageNumber, pageSize);

        var result = await _mediator.Send(
            new GetNotificationsQuery(pageNumber, pageSize), cancellationToken);

        if (!result.IsSuccess)
            return BadRequest(ApiResponse<object>.Fail(result.Error!));

        var paged = PagedResult<NotificationDto>.Create(
            result.Value!.Items, result.Value.PageNumber,
            result.Value.PageSize, result.Value.TotalCount);

        return Ok(ApiResponse<PagedResult<NotificationDto>>.Ok(
            paged, "Notifications retrieved successfully"));
    }

    /// <summary>
    /// Returns notification delivery statistics (unread count).
    /// Requires: Administrator or Manager role.
    /// </summary>
    /// <response code="200">Notification stats.</response>
    /// <remarks>
    /// Currently returns the unread count via GetUnreadNotificationCountQuery.
    /// A dedicated admin stats query (by channel, delivery status, date range)
    /// can be added when the requirement matures.
    /// </remarks>
    [HttpGet("stats")]
    [Authorize(Policy = AdminPolicyNames.Notifications.View)]
    [ProducesResponseType(typeof(ApiResponse<UnreadCountDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStats(CancellationToken cancellationToken)
    {
        LogGettingNotificationStats();

        var result = await _mediator.Send(
            new GetUnreadNotificationCountQuery(), cancellationToken);

        if (!result.IsSuccess)
            return BadRequest(ApiResponse<object>.Fail(result.Error!));

        return Ok(ApiResponse<UnreadCountDto>.Ok(
            result.Value!, "Notification stats retrieved successfully"));
    }

    // ── Commands ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Retries delivery of a failed notification.
    /// Requires: Administrator role.
    /// </summary>
    /// <param name="id">Notification ID to retry.</param>
    /// <response code="200">Notification retry queued.</response>
    /// <response code="400">Notification not in Failed status.</response>
    /// <response code="404">Notification not found.</response>
    /// <remarks>
    /// TODO: Implement RetryNotificationCommand in the Application layer.
    /// This endpoint is stubbed pending the retry command handler.
    /// </remarks>
    [HttpPost("{id:guid}/retry")]
    [Authorize(Policy = AdminPolicyNames.Notifications.Retry)]
    [ProducesResponseType(typeof(ApiResponse<NotificationDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RetryNotification(
        Guid id,
        CancellationToken cancellationToken)
    {
        LogRetryingNotification(id);

        // TODO: Replace with RetryNotificationCommand when implemented.
        // var result = await _mediator.Send(new RetryNotificationCommand(id), cancellationToken);

        _ = cancellationToken;
        return BadRequest(ApiResponse<object>.Fail(
            "Notification retry is not yet implemented. A RetryNotificationCommand handler is required."));
    }

    #region Logging

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Admin listing notifications — page {Page}, size {Size}")]
    private partial void LogListingNotifications(int page, int size);

    [LoggerMessage(Level = LogLevel.Information, Message = "Admin getting notification stats")]
    private partial void LogGettingNotificationStats();

    [LoggerMessage(Level = LogLevel.Information, Message = "Admin retrying notification {NotificationId}")]
    private partial void LogRetryingNotification(Guid notificationId);

    #endregion
}
