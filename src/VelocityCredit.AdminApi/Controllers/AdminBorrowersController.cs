using VelocityCredit.AdminApi.Authorization;
using VelocityCredit.Application.Lending.Commands.Borrower;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;
using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace VelocityCredit.AdminApi.Controllers;

/// <summary>
/// Admin endpoints for borrower KYC review.
/// Requires Administrator or Manager role.
/// </summary>
[ApiController]
[Route("api/v{version:apiVersion}/admin/borrowers")]
[ApiVersion("1.0")]
[Authorize(Policy = AdminPolicyNames.Lending.ReviewKyc)]
[Produces("application/json")]
public partial class AdminBorrowersController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ILogger<AdminBorrowersController> _logger;

    public AdminBorrowersController(IMediator mediator, ILogger<AdminBorrowersController> logger)
    {
        _mediator = mediator;
        _logger = logger;
    }

    /// <summary>
    /// Verifies a borrower's KYC submission.
    /// Transitions KYC status: Submitted → Verified.
    /// </summary>
    /// <param name="borrowerId">Borrower ID whose KYC should be verified.</param>
    /// <response code="200">KYC verified.</response>
    /// <response code="400">KYC not in Submitted status.</response>
    /// <response code="404">Borrower not found.</response>
    [HttpPost("{borrowerId:guid}/kyc/verify")]
    [ProducesResponseType(typeof(ApiResponse<BorrowerProfileDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> VerifyKyc(Guid borrowerId, CancellationToken cancellationToken)
    {
        LogVerifyingKyc(borrowerId);
        var result = await _mediator.Send(new VerifyKycCommand(borrowerId), cancellationToken);
        if (!result.IsSuccess)
        {
            if (result.Error!.Contains("not found", StringComparison.OrdinalIgnoreCase))
                return NotFound(ApiResponse<object>.Fail(result.Error!));

            return BadRequest(ApiResponse<object>.Fail(result.Error!));
        }

        LogKycVerified(borrowerId);
        return Ok(ApiResponse<BorrowerProfileDto>.Ok(result.Value!, "KYC verified successfully"));
    }

    /// <summary>
    /// Rejects a borrower's KYC submission with a reason.
    /// Transitions KYC status: Submitted → Rejected.
    /// </summary>
    /// <param name="borrowerId">Borrower ID whose KYC should be rejected.</param>
    /// <param name="request">Rejection reason (required).</param>
    /// <response code="200">KYC rejected.</response>
    /// <response code="400">KYC not in Submitted status or missing rejection reason.</response>
    /// <response code="404">Borrower not found.</response>
    [HttpPost("{borrowerId:guid}/kyc/reject")]
    [ProducesResponseType(typeof(ApiResponse<BorrowerProfileDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RejectKyc(
        Guid borrowerId,
        [FromBody] RejectKycRequest request,
        CancellationToken cancellationToken)
    {
        LogRejectingKyc(borrowerId);
        var result = await _mediator.Send(
            new RejectKycCommand(borrowerId, request.RejectionReason), cancellationToken);
        if (!result.IsSuccess)
        {
            if (result.Error!.Contains("not found", StringComparison.OrdinalIgnoreCase))
                return NotFound(ApiResponse<object>.Fail(result.Error!));

            return BadRequest(ApiResponse<object>.Fail(result.Error!));
        }

        LogKycRejected(borrowerId);
        return Ok(ApiResponse<BorrowerProfileDto>.Ok(result.Value!, "KYC rejected"));
    }

    #region Logging

    [LoggerMessage(Level = LogLevel.Information, Message = "Admin verifying KYC for borrower {BorrowerId}")]
    private partial void LogVerifyingKyc(Guid borrowerId);

    [LoggerMessage(Level = LogLevel.Information, Message = "KYC verified for borrower {BorrowerId}")]
    private partial void LogKycVerified(Guid borrowerId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Admin rejecting KYC for borrower {BorrowerId}")]
    private partial void LogRejectingKyc(Guid borrowerId);

    [LoggerMessage(Level = LogLevel.Information, Message = "KYC rejected for borrower {BorrowerId}")]
    private partial void LogKycRejected(Guid borrowerId);

    #endregion
}
