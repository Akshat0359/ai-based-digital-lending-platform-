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
/// Admin endpoints for the Razorpay dispute (chargeback) workflow.
/// Phase 03 §20.2 (A8–A11).
/// </summary>
[ApiController]
[Route("api/v{version:apiVersion}/admin/disputes")]
[ApiVersion("1.0")]
[Authorize]
[Produces("application/json")]
public partial class AdminDisputesController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ILogger<AdminDisputesController> _logger;

    public AdminDisputesController(IMediator mediator, ILogger<AdminDisputesController> logger)
    {
        _mediator = mediator;
        _logger = logger;
    }

    /// <summary>Returns a paginated list of disputes. Phase 03 §20.2 (A8).</summary>
    [HttpGet]
    [Authorize(Policy = AdminPolicyNames.Disputes.View)]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<DisputeDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] DisputeStatus? status = null,
        [FromQuery] DateTime? raisedFrom = null,
        [FromQuery] DateTime? raisedTo = null,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        pageNumber = Math.Max(1, pageNumber);
        pageSize = Math.Clamp(pageSize, 1, 200);

        var result = await _mediator.Send(
            new ListDisputesQuery(status, raisedFrom, raisedTo, pageNumber, pageSize),
            cancellationToken);
        if (!result.IsSuccess)
            return BadRequest(ApiResponse<object>.Fail(result.Error!));

        var paged = PagedResult<DisputeDto>.Create(
            result.Value!.Items, result.Value.PageNumber,
            result.Value.PageSize, result.Value.TotalCount);

        return Ok(ApiResponse<PagedResult<DisputeDto>>.Ok(
            paged, "Disputes retrieved successfully"));
    }

    /// <summary>Returns full detail for a single dispute. Phase 03 §20.2 (A9).</summary>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = AdminPolicyNames.Disputes.View)]
    [ProducesResponseType(typeof(ApiResponse<DisputeDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetDisputeByIdQuery(id), cancellationToken);
        if (!result.IsSuccess)
        {
            if (result.Error!.Contains("not found", StringComparison.OrdinalIgnoreCase))
                return NotFound(ApiResponse<object>.Fail(result.Error!));
            return BadRequest(ApiResponse<object>.Fail(result.Error!));
        }
        return Ok(ApiResponse<DisputeDto>.Ok(result.Value!, "Dispute retrieved successfully"));
    }

    /// <summary>Submits evidence to Razorpay for an open dispute. Phase 03 §20.2 (A10).</summary>
    [HttpPost("{id:guid}/evidence")]
    [Authorize(Policy = AdminPolicyNames.Disputes.SubmitEvidence)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SubmitEvidence(
        Guid id,
        [FromBody] AdminDisputeEvidenceRequest request,
        CancellationToken cancellationToken)
    {
        LogSubmitEvidence(id, request.EvidenceDocumentId);
        var result = await _mediator.Send(
            new SubmitDisputeEvidenceCommand(
                id,
                request.EvidenceDocumentId,
                request.Summary,
                request.CustomerCommunication,
                request.Note),
            cancellationToken);
        if (!result.IsSuccess)
        {
            if (result.Error!.Contains("not found", StringComparison.OrdinalIgnoreCase))
                return NotFound(ApiResponse<object>.Fail(result.Error!));
            return BadRequest(ApiResponse<object>.Fail(result.Error!));
        }
        return Ok(ApiResponse<bool>.Ok(true, "Dispute evidence submitted"));
    }

    /// <summary>Escalates a dispute (internal audit-only). Phase 03 §20.2 (A11).</summary>
    [HttpPost("{id:guid}/escalate")]
    [Authorize(Policy = AdminPolicyNames.Disputes.Escalate)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Escalate(
        Guid id,
        [FromBody] AdminDisputeEscalateRequest request,
        CancellationToken cancellationToken)
    {
        LogEscalate(id);
        var result = await _mediator.Send(
            new EscalateDisputeCommand(id, request.Note), cancellationToken);
        if (!result.IsSuccess)
        {
            if (result.Error!.Contains("not found", StringComparison.OrdinalIgnoreCase))
                return NotFound(ApiResponse<object>.Fail(result.Error!));
            return BadRequest(ApiResponse<object>.Fail(result.Error!));
        }
        return Ok(ApiResponse<bool>.Ok(true, "Dispute escalated"));
    }

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Admin submitting dispute evidence for {DisputeId}, document {DocumentId}")]
    private partial void LogSubmitEvidence(Guid disputeId, Guid documentId);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Admin escalating dispute {DisputeId}")]
    private partial void LogEscalate(Guid disputeId);
}

/// <summary>Body for submit-dispute-evidence (Phase 03 §20.2 A10).</summary>
public sealed class AdminDisputeEvidenceRequest
{
    public Guid EvidenceDocumentId { get; init; }
    public string? Summary { get; init; }
    public string? CustomerCommunication { get; init; }
    public string? Note { get; init; }
}

/// <summary>Body for escalate-dispute (Phase 03 §20.2 A11).</summary>
public sealed class AdminDisputeEscalateRequest
{
    public string Note { get; init; } = string.Empty;
}
