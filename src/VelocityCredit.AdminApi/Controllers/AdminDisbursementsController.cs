using VelocityCredit.AdminApi.Authorization;
using VelocityCredit.Application.Payments.Commands;
using VelocityCredit.Application.Payments.Queries;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Payments;
using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace VelocityCredit.AdminApi.Controllers;

/// <summary>
/// Admin endpoints for disbursement management including initiating transfers,
/// viewing status, and retrying failed disbursements.
/// Per-method authorization controls access to individual operations.
/// </summary>
[ApiController]
[Route("api/v{version:apiVersion}/admin")]
[ApiVersion("1.0")]
[Produces("application/json")]
public partial class AdminDisbursementsController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ILogger<AdminDisbursementsController> _logger;

    public AdminDisbursementsController(IMediator mediator, ILogger<AdminDisbursementsController> logger)
    {
        _mediator = mediator;
        _logger = logger;
    }

    // ── Commands ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Initiates a disbursement transfer to the borrower's bank account.
    /// This creates a Razorpay Routes transfer for the sanctioned loan amount.
    /// Requires: Administrator role.
    /// </summary>
    /// <param name="loanId">Loan ID to disburse.</param>
    /// <param name="request">Beneficiary bank account details.</param>
    /// <response code="200">Disbursement initiated.</response>
    /// <response code="400">Loan not in eligible status or validation error.</response>
    /// <response code="404">Loan not found.</response>
    [HttpPost("loans/{loanId:guid}/disburse")]
    [Authorize(Policy = AdminPolicyNames.Disbursements.Initiate)]
    [ProducesResponseType(typeof(ApiResponse<DisbursementTransferDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> InitiateDisbursement(
        Guid loanId,
        [FromBody] AdminDisbursementRequest request,
        CancellationToken cancellationToken)
    {
        LogInitiatingDisbursement(loanId);

        var command = new InitiateDisbursementCommand(
            loanId,
            request.BeneficiaryName,
            request.BeneficiaryAccountNumber,
            request.BeneficiaryIfsc);

        var result = await _mediator.Send(command, cancellationToken);
        if (!result.IsSuccess)
        {
            if (result.Error!.Contains("not found", StringComparison.OrdinalIgnoreCase))
                return NotFound(ApiResponse<object>.Fail(result.Error!));

            return BadRequest(ApiResponse<object>.Fail(result.Error!));
        }

        LogDisbursementInitiated(loanId);
        return Ok(ApiResponse<DisbursementTransferDto>.Ok(
            result.Value!, "Disbursement initiated successfully"));
    }

    // ── Queries ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Returns the disbursement transfer status for a specific loan.
    /// Requires: Administrator or Manager role.
    /// </summary>
    /// <param name="loanId">Loan ID to look up.</param>
    /// <response code="200">Disbursement detail.</response>
    /// <response code="404">Disbursement not found for this loan.</response>
    [HttpGet("disbursements/by-loan/{loanId:guid}")]
    [Authorize(Policy = AdminPolicyNames.Disbursements.View)]
    [ProducesResponseType(typeof(ApiResponse<DisbursementTransferDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetDisbursementByLoan(
        Guid loanId,
        CancellationToken cancellationToken)
    {
        LogGettingDisbursement(loanId);

        var result = await _mediator.Send(
            new GetDisbursementStatusQuery(loanId), cancellationToken);
        if (!result.IsSuccess)
        {
            if (result.Error!.Contains("not found", StringComparison.OrdinalIgnoreCase))
                return NotFound(ApiResponse<object>.Fail(result.Error!));

            return BadRequest(ApiResponse<object>.Fail(result.Error!));
        }

        return Ok(ApiResponse<DisbursementTransferDto>.Ok(
            result.Value!, "Disbursement retrieved successfully"));
    }

    /// <summary>
    /// Returns the detail of a specific disbursement by its ID.
    /// Requires: Administrator or Manager role.
    /// </summary>
    /// <param name="id">Disbursement ID.</param>
    /// <response code="200">Disbursement detail.</response>
    /// <response code="404">Disbursement not found.</response>
    /// <remarks>
    /// TODO: Implement GetDisbursementByIdQuery in the Application layer.
    /// Currently uses loan-based lookup via GetDisbursementStatusQuery.
    /// </remarks>
    [HttpGet("disbursements/{id:guid}")]
    [Authorize(Policy = AdminPolicyNames.Disbursements.View)]
    [ProducesResponseType(typeof(ApiResponse<DisbursementTransferDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetDisbursement(
        Guid id,
        CancellationToken cancellationToken)
    {
        LogGettingDisbursementById(id);

        // TODO: Replace with GetDisbursementByIdQuery when implemented.
        // Currently the Application layer only supports lookup by loan ID.
        // var result = await _mediator.Send(new GetDisbursementByIdQuery(id), cancellationToken);

        _ = cancellationToken;
        return NotFound(ApiResponse<object>.Fail(
            $"Disbursement {id} lookup by ID is not yet implemented. " +
            "Use GET /disbursements/by-loan/{{loanId}} instead."));
    }

    /// <summary>
    /// Retries a failed disbursement transfer.
    /// Requires: Administrator role.
    /// </summary>
    /// <param name="id">Disbursement ID to retry.</param>
    /// <response code="200">Disbursement retry initiated.</response>
    /// <response code="400">Disbursement not in Failed status.</response>
    /// <response code="404">Disbursement not found.</response>
    /// <remarks>
    /// TODO: Implement RetryDisbursementCommand in the Application layer.
    /// This endpoint is stubbed pending the retry command handler.
    /// </remarks>
    [HttpPost("disbursements/{id:guid}/retry")]
    [Authorize(Policy = AdminPolicyNames.Disbursements.Retry)]
    [ProducesResponseType(typeof(ApiResponse<DisbursementTransferDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RetryDisbursement(
        Guid id,
        CancellationToken cancellationToken)
    {
        LogRetryingDisbursement(id);

        // TODO: Replace with RetryDisbursementCommand when implemented.
        // var result = await _mediator.Send(new RetryDisbursementCommand(id), cancellationToken);

        _ = cancellationToken;
        return BadRequest(ApiResponse<object>.Fail(
            "Disbursement retry is not yet implemented. A RetryDisbursementCommand handler is required."));
    }

    #region Logging

    [LoggerMessage(Level = LogLevel.Information, Message = "Admin initiating disbursement for loan {LoanId}")]
    private partial void LogInitiatingDisbursement(Guid loanId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Disbursement initiated for loan {LoanId}")]
    private partial void LogDisbursementInitiated(Guid loanId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Admin getting disbursement for loan {LoanId}")]
    private partial void LogGettingDisbursement(Guid loanId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Admin getting disbursement {DisbursementId}")]
    private partial void LogGettingDisbursementById(Guid disbursementId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Admin retrying disbursement {DisbursementId}")]
    private partial void LogRetryingDisbursement(Guid disbursementId);

    #endregion
}
