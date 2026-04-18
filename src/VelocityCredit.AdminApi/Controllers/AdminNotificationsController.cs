using VelocityCredit.AdminApi.Authorization;
using VelocityCredit.Application.Admin.Commands.Retry;
using VelocityCredit.Application.Notifications.Queries;
using VelocityCredit.Contracts.Admin;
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
    /// Returns a paged list of notifications.
    /// Requires: Administrator or Manager role.
    /// </summary>
    /// <param name="pageNumber">Page number (1-based).</param>
    /// <param name="pageSize">Page size (max 100).</param>
    /// <response code="200">Paged list of notifications.</response>
    /// <remarks>
    /// Currently returns the calling admin user's notifications. A dedicated
    /// admin-scoped query (e.g. GetAllNotificationsQuery with channel/status/user filters)
    /// should replace this once the requirement matures.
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
    /// <param name="request">Retry reason (required for audit).</param>
    /// <response code="200">Notification retry queued.</response>
    /// <response code="400">Notification not in Failed status or validation error.</response>
    /// <response code="404">Notification not found.</response>
    [HttpPost("{id:guid}/retry")]
    [Authorize(Policy = AdminPolicyNames.Notifications.Retry)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RetryNotification(
        Guid id,
        [FromBody] AdminRetryNotificationRequest request,
        CancellationToken cancellationToken)
    {
        LogRetryingNotification(id);

        if (string.IsNullOrWhiteSpace(request?.Reason))
        {
            return BadRequest(ApiResponse<object>.Fail("A retry reason is required."));
        }

        var result = await _mediator.Send(
            new RetryNotificationCommand(id, request.Reason), cancellationToken);

        if (!result.IsSuccess)
        {
            if (result.Error!.Contains("not found", StringComparison.OrdinalIgnoreCase))
                return NotFound(ApiResponse<object>.Fail(result.Error!));

            return BadRequest(ApiResponse<object>.Fail(result.Error!));
        }

        return Ok(ApiResponse<object>.Ok(
            new { id = result.Value }, "Notification retry queued"));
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
