using VelocityCredit.AdminApi.Authorization;
using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace VelocityCredit.AdminApi.Controllers;

/// <summary>
/// Phase 5 endpoints: full review detail, batch review, assignment, and request-info.
/// </summary>
public partial class AdminApplicationsController
{
    // ── Phase 5 Queries ───────────────────────────────────────────────────────

    /// <summary>
    /// Returns the full review data for an application, including applicant, financial,
    /// AI assessment, documents, and status history.
    /// Requires: ViewApplicationQueue policy.
    /// </summary>
    /// <param name="id">Application ID.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <response code="200">Full application review data.</response>
    /// <response code="404">Application not found.</response>
    /// <response code="501">Not yet implemented.</response>
    [HttpGet("{id:guid}/full")]
    [Authorize(Policy = AdminPolicyNames.Lending.ViewApplicationQueue)]
    [ProducesResponseType(typeof(ApiResponse<ApplicationReviewDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetFullReview(Guid id, CancellationToken cancellationToken)
    {
        LogGettingFullReview(id);

        // TODO: Wire to GetApplicationFullReviewQuery via MediatR
        // var result = await _mediator.Send(new GetApplicationFullReviewQuery(id), cancellationToken);
        // if (result is null)
        //     return NotFound(ApiResponse<object>.Fail($"Application {id} not found"));
        // return Ok(ApiResponse<ApplicationReviewDto>.Ok(result, "Full review data retrieved successfully"));

        await Task.CompletedTask;
        return StatusCode(StatusCodes.Status501NotImplemented,
            ApiResponse<object>.Fail("GetApplicationFullReviewQuery not yet implemented"));
    }

    // ── Phase 5 Commands ──────────────────────────────────────────────────────

    /// <summary>
    /// Reviews multiple applications in a single batch operation.
    /// Maximum of 50 applications per batch.
    /// Requires: ReviewApplications policy.
    /// </summary>
    /// <param name="request">Batch review request containing application IDs and decision.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <response code="200">Batch review results.</response>
    /// <response code="400">Validation error (e.g., too many applications).</response>
    /// <response code="501">Not yet implemented.</response>
    [HttpPost("batch-review")]
    [Authorize(Policy = AdminPolicyNames.Lending.ReviewApplications)]
    [ProducesResponseType(typeof(ApiResponse<BatchReviewResultDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> BatchReview(
        [FromBody] BatchReviewRequest request,
        CancellationToken cancellationToken)
    {
        if (request.ApplicationIds.Count == 0)
            return BadRequest(ApiResponse<object>.Fail("At least one application ID is required"));

        if (request.ApplicationIds.Count > 50)
            return BadRequest(ApiResponse<object>.Fail("Batch review supports a maximum of 50 applications"));

        LogBatchReview(request.ApplicationIds.Count, request.Decision.ToString());

        // TODO: Wire to BatchReviewApplicationsCommand via MediatR
        // var result = await _mediator.Send(new BatchReviewApplicationsCommand(request), cancellationToken);
        // return Ok(ApiResponse<BatchReviewResultDto>.Ok(result, "Batch review completed"));

        await Task.CompletedTask;
        return StatusCode(StatusCodes.Status501NotImplemented,
            ApiResponse<object>.Fail("BatchReviewApplicationsCommand not yet implemented"));
    }

    /// <summary>
    /// Assigns an application to a specific admin reviewer.
    /// Requires: AssignApplications policy.
    /// </summary>
    /// <param name="id">Application ID.</param>
    /// <param name="request">Assignment request containing the target admin user.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <response code="200">Application assignment result.</response>
    /// <response code="400">Validation error.</response>
    /// <response code="501">Not yet implemented.</response>
    [HttpPost("{id:guid}/assign")]
    [Authorize(Policy = AdminPolicyNames.Lending.AssignApplications)]
    [ProducesResponseType(typeof(ApiResponse<ApplicationAssignmentDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Assign(
        Guid id,
        [FromBody] AssignApplicationRequest request,
        CancellationToken cancellationToken)
    {
        LogAssigningApplication(id, request.AdminUserId);

        // TODO: Wire to AssignApplicationCommand via MediatR
        // var result = await _mediator.Send(new AssignApplicationCommand(id, request), cancellationToken);
        // if (!result.IsSuccess)
        //     return BadRequest(ApiResponse<object>.Fail(result.Error!));
        // return Ok(ApiResponse<ApplicationAssignmentDto>.Ok(result.Value!, "Application assigned successfully"));

        await Task.CompletedTask;
        return StatusCode(StatusCodes.Status501NotImplemented,
            ApiResponse<object>.Fail("AssignApplicationCommand not yet implemented"));
    }

    /// <summary>
    /// Requests additional information or documents from the applicant.
    /// Requires: ReviewApplications policy.
    /// </summary>
    /// <param name="id">Application ID.</param>
    /// <param name="request">Request containing document types and optional message.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <response code="200">Request-info result with deadline and notification status.</response>
    /// <response code="400">Validation error (e.g., empty document types).</response>
    /// <response code="501">Not yet implemented.</response>
    [HttpPost("{id:guid}/request-info")]
    [Authorize(Policy = AdminPolicyNames.Lending.ReviewApplications)]
    [ProducesResponseType(typeof(ApiResponse<RequestInfoResultDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> RequestInfo(
        Guid id,
        [FromBody] RequestInfoRequest request,
        CancellationToken cancellationToken)
    {
        if (request.RequestedDocumentTypes.Count == 0)
            return BadRequest(ApiResponse<object>.Fail("At least one document type must be requested"));

        LogRequestingInfo(id, request.RequestedDocumentTypes.Count);

        // TODO: Wire to RequestInfoCommand via MediatR
        // var result = await _mediator.Send(new RequestInfoCommand(id, request), cancellationToken);
        // if (!result.IsSuccess)
        //     return BadRequest(ApiResponse<object>.Fail(result.Error!));
        // return Ok(ApiResponse<RequestInfoResultDto>.Ok(result.Value!, "Information requested from applicant"));

        await Task.CompletedTask;
        return StatusCode(StatusCodes.Status501NotImplemented,
            ApiResponse<object>.Fail("RequestInfoCommand not yet implemented"));
    }

    #region Phase 5 Logging

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Admin getting full review data for application {ApplicationId}")]
    private partial void LogGettingFullReview(Guid applicationId);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Admin batch reviewing {Count} applications with decision {Decision}")]
    private partial void LogBatchReview(int count, string decision);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Admin assigning application {ApplicationId} to admin {AdminUserId}")]
    private partial void LogAssigningApplication(Guid applicationId, Guid adminUserId);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Admin requesting {DocumentCount} document(s) for application {ApplicationId}")]
    private partial void LogRequestingInfo(Guid applicationId, int documentCount);

    #endregion
}
