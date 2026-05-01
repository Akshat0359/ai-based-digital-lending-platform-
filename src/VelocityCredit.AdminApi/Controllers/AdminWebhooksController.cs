using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VelocityCredit.AdminApi.Authorization;
using VelocityCredit.Application.Payments.Commands;
using VelocityCredit.Application.Payments.Queries;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Payments;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.AdminApi.Controllers;

/// <summary>
/// Admin endpoints for the inbound Razorpay webhook audit log
/// (Phase 03 §20.2, A1–A4). All endpoints are policy-gated through the
/// <see cref="AdminPolicyNames.Webhooks"/> policy family.
/// </summary>
[ApiController]
[Route("api/v{version:apiVersion}/admin/webhooks")]
[ApiVersion("1.0")]
[Authorize]
[Produces("application/json")]
public partial class AdminWebhooksController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ILogger<AdminWebhooksController> _logger;

    public AdminWebhooksController(IMediator mediator, ILogger<AdminWebhooksController> logger)
    {
        _mediator = mediator;
        _logger = logger;
    }

    /// <summary>Returns a paginated list of webhook events. Phase 03 §20.2 (A1).</summary>
    [HttpGet]
    [Authorize(Policy = AdminPolicyNames.Webhooks.View)]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<WebhookEventSummaryDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] WebhookEventStatus? status = null,
        [FromQuery] string? eventType = null,
        [FromQuery] DateTime? receivedFrom = null,
        [FromQuery] DateTime? receivedTo = null,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        pageNumber = Math.Max(1, pageNumber);
        pageSize = Math.Clamp(pageSize, 1, 200);

        var result = await _mediator.Send(
            new ListWebhookEventsQuery(status, eventType, receivedFrom, receivedTo, pageNumber, pageSize),
            cancellationToken);
        if (!result.IsSuccess)
            return BadRequest(ApiResponse<object>.Fail(result.Error!));

        var paged = PagedResult<WebhookEventSummaryDto>.Create(
            result.Value!.Items, result.Value.PageNumber,
            result.Value.PageSize, result.Value.TotalCount);

        return Ok(ApiResponse<PagedResult<WebhookEventSummaryDto>>.Ok(
            paged, "Webhook events retrieved successfully"));
    }

    /// <summary>Returns full detail (including raw body) for a single webhook event. Phase 03 §20.2 (A2).</summary>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = AdminPolicyNames.Webhooks.View)]
    [ProducesResponseType(typeof(ApiResponse<WebhookEventDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetWebhookEventDetailQuery(id), cancellationToken);
        if (!result.IsSuccess)
        {
            if (result.Error!.Contains("not found", StringComparison.OrdinalIgnoreCase))
                return NotFound(ApiResponse<object>.Fail(result.Error!));
            return BadRequest(ApiResponse<object>.Fail(result.Error!));
        }
        return Ok(ApiResponse<WebhookEventDetailDto>.Ok(result.Value!, "Webhook event retrieved successfully"));
    }

    /// <summary>Re-runs the webhook dispatcher against a failed event. Phase 03 §20.2 (A3).</summary>
    [HttpPost("{id:guid}/retry")]
    [Authorize(Policy = AdminPolicyNames.Webhooks.Retry)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Retry(Guid id, CancellationToken cancellationToken)
    {
        LogRetry(id);
        var result = await _mediator.Send(new RetryWebhookEventCommand(id), cancellationToken);
        if (!result.IsSuccess)
        {
            if (result.Error!.Contains("not found", StringComparison.OrdinalIgnoreCase))
                return NotFound(ApiResponse<object>.Fail(result.Error!));
            return BadRequest(ApiResponse<object>.Fail(result.Error!));
        }
        return Ok(ApiResponse<bool>.Ok(true, "Webhook event retry triggered"));
    }

    /// <summary>Force-marks a webhook event resolved (audit-only). Phase 03 §20.2 (A4).</summary>
    [HttpPost("{id:guid}/resolve")]
    [Authorize(Policy = AdminPolicyNames.Webhooks.Resolve)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Resolve(
        Guid id,
        [FromBody] AdminResolveWebhookRequest request,
        CancellationToken cancellationToken)
    {
        LogResolve(id);
        var result = await _mediator.Send(
            new MarkWebhookEventResolvedCommand(id, request.Note), cancellationToken);
        if (!result.IsSuccess)
        {
            if (result.Error!.Contains("not found", StringComparison.OrdinalIgnoreCase))
                return NotFound(ApiResponse<object>.Fail(result.Error!));
            return BadRequest(ApiResponse<object>.Fail(result.Error!));
        }
        return Ok(ApiResponse<bool>.Ok(true, "Webhook event marked resolved"));
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Admin retrying webhook event {Id}")]
    private partial void LogRetry(Guid id);

    [LoggerMessage(Level = LogLevel.Information, Message = "Admin resolving webhook event {Id}")]
    private partial void LogResolve(Guid id);
}

/// <summary>Body for the resolve-webhook endpoint (Phase 03 §20.2 A4).</summary>
public sealed class AdminResolveWebhookRequest
{
    public string Note { get; init; } = string.Empty;
}
