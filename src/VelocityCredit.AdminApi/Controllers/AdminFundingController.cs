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
/// Admin endpoints for the merchant funding ledger. Phase 03 §20.2 (A12–A14).
/// </summary>
[ApiController]
[Route("api/v{version:apiVersion}/admin/funding-ledger")]
[ApiVersion("1.0")]
[Authorize]
[Produces("application/json")]
public partial class AdminFundingController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ILogger<AdminFundingController> _logger;

    public AdminFundingController(IMediator mediator, ILogger<AdminFundingController> logger)
    {
        _mediator = mediator;
        _logger = logger;
    }

    /// <summary>Returns paginated funding ledger entries. Phase 03 §20.2 (A12).</summary>
    [HttpGet]
    [Authorize(Policy = AdminPolicyNames.Funding.View)]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<FundingLedgerEntryDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] FundingDirection? direction = null,
        [FromQuery] DateTime? occurredFrom = null,
        [FromQuery] DateTime? occurredTo = null,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        pageNumber = Math.Max(1, pageNumber);
        pageSize = Math.Clamp(pageSize, 1, 200);

        var result = await _mediator.Send(
            new ListFundingLedgerQuery(direction, occurredFrom, occurredTo, pageNumber, pageSize),
            cancellationToken);
        if (!result.IsSuccess)
            return BadRequest(ApiResponse<object>.Fail(result.Error!));

        var paged = PagedResult<FundingLedgerEntryDto>.Create(
            result.Value!.Items, result.Value.PageNumber,
            result.Value.PageSize, result.Value.TotalCount);

        return Ok(ApiResponse<PagedResult<FundingLedgerEntryDto>>.Ok(
            paged, "Funding ledger retrieved successfully"));
    }

    /// <summary>Records a manual top-up entry. Phase 03 §20.2 (A13).</summary>
    [HttpPost("top-up")]
    [Authorize(Policy = AdminPolicyNames.Funding.Record)]
    [ProducesResponseType(typeof(ApiResponse<FundingLedgerEntryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> RecordTopUp(
        [FromBody] RecordFundingTopUpRequest request,
        CancellationToken cancellationToken)
    {
        LogRecordingTopUp(request.Amount, request.Source);
        var result = await _mediator.Send(
            new RecordFundingTopUpCommand(
                request.OccurredAt,
                request.Amount,
                request.Source,
                request.ReferenceId,
                request.Notes),
            cancellationToken);
        if (!result.IsSuccess)
            return BadRequest(ApiResponse<object>.Fail(result.Error!));
        return Ok(ApiResponse<FundingLedgerEntryDto>.Ok(result.Value!, "Top-up recorded"));
    }

    /// <summary>
    /// Returns the KPI strip — current balance, 30-day disbursed/topped-up,
    /// and projected runway. Phase 03 §20.2 (A14).
    /// </summary>
    [HttpGet("balance")]
    [Authorize(Policy = AdminPolicyNames.Funding.View)]
    [ProducesResponseType(typeof(ApiResponse<FundingBalanceSnapshotDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Balance(CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetFundingBalanceQuery(), cancellationToken);
        if (!result.IsSuccess)
            return BadRequest(ApiResponse<object>.Fail(result.Error!));
        return Ok(ApiResponse<FundingBalanceSnapshotDto>.Ok(
            result.Value!, "Funding balance retrieved successfully"));
    }

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Admin recording funding top-up — amount {Amount}, source {Source}")]
    private partial void LogRecordingTopUp(decimal amount, string source);
}
