using VelocityCredit.AdminApi.Authorization;
using VelocityCredit.Application.Lending.Commands.LoanApplication;
using VelocityCredit.Application.Lending.Queries.Document;
using VelocityCredit.Application.Lending.Queries.LoanApplication;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;
using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace VelocityCredit.AdminApi.Controllers;

/// <summary>
/// Admin endpoints for the loan application review queue.
/// Covers queue listing, detail view, pick-up, and approve/reject decisions.
/// </summary>
[ApiController]
[Route("api/v{version:apiVersion}/admin/applications")]
[ApiVersion("1.0")]
[Produces("application/json")]
public partial class AdminApplicationsController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ILogger<AdminApplicationsController> _logger;

    public AdminApplicationsController(IMediator mediator, ILogger<AdminApplicationsController> logger)
    {
        _mediator = mediator;
        _logger = logger;
    }

    // ── Queries ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Returns the admin application review queue with rich filtering and sorting.
    /// Requires: Administrator or Manager role.
    /// </summary>
    /// <response code="200">Paged list of application summaries.</response>
    [HttpGet]
    [Authorize(Policy = AdminPolicyNames.Lending.ViewApplicationQueue)]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<LoanApplicationSummaryDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetQueue(
        [FromQuery] ApplicationStatus? status = null,
        [FromQuery] DateTime? dateFrom = null,
        [FromQuery] DateTime? dateTo = null,
        [FromQuery] decimal? minAmount = null,
        [FromQuery] decimal? maxAmount = null,
        [FromQuery] string sortBy = "CreatedAt",
        [FromQuery] bool ascending = false,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        pageNumber = Math.Max(1, pageNumber);
        pageSize = Math.Clamp(pageSize, 1, 100);

        LogGettingQueue(pageNumber, pageSize, status);
        var result = await _mediator.Send(
            new GetAdminApplicationQueueQuery(
                status, dateFrom, dateTo, minAmount, maxAmount,
                sortBy, ascending, pageNumber, pageSize),
            cancellationToken);

        return Ok(ApiResponse<PagedResult<LoanApplicationSummaryDto>>.Ok(
            result, "Application queue retrieved successfully"));
    }

    /// <summary>
    /// Returns full admin detail of a loan application, including borrower profile.
    /// Requires: Administrator or Manager role.
    /// </summary>
    /// <param name="id">Application ID.</param>
    /// <response code="200">Admin application detail.</response>
    /// <response code="404">Application not found.</response>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = AdminPolicyNames.Lending.ViewApplicationQueue)]
    [ProducesResponseType(typeof(ApiResponse<AdminApplicationDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetDetail(Guid id, CancellationToken cancellationToken)
    {
        LogGettingDetail(id);
        var result = await _mediator.Send(new GetAdminApplicationDetailQuery(id), cancellationToken);
        if (result is null)
            return NotFound(ApiResponse<object>.Fail($"Application {id} not found"));

        return Ok(ApiResponse<AdminApplicationDetailDto>.Ok(result, "Application detail retrieved successfully"));
    }

    // ── Commands ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Picks up an application for review, assigning it to the current admin.
    /// Transitions status: Submitted → UnderReview.
    /// Requires: Administrator or Manager role.
    /// </summary>
    /// <param name="id">Application ID.</param>
    /// <response code="200">Application picked up.</response>
    /// <response code="400">Application not in Submitted status.</response>
    [HttpPost("{id:guid}/pick-up")]
    [Authorize(Policy = AdminPolicyNames.Lending.ReviewApplications)]
    [ProducesResponseType(typeof(ApiResponse<LoanApplicationDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> PickUp(Guid id, CancellationToken cancellationToken)
    {
        LogPickingUp(id);
        var result = await _mediator.Send(new PickUpApplicationCommand(id), cancellationToken);
        if (!result.IsSuccess)
            return BadRequest(ApiResponse<object>.Fail(result.Error!));

        return Ok(ApiResponse<LoanApplicationDetailDto>.Ok(result.Value!, "Application picked up for review"));
    }

    /// <summary>
    /// Approves or rejects a loan application.
    /// Approve → status becomes Approved; Reject → status becomes Rejected.
    /// Requires: Administrator or Manager role.
    /// </summary>
    /// <param name="id">Application ID.</param>
    /// <param name="request">Review decision with optional conditions and rejection reason.</param>
    /// <response code="200">Application reviewed.</response>
    /// <response code="400">Application not in UnderReview status or validation error.</response>
    [HttpPost("{id:guid}/review")]
    [Authorize(Policy = AdminPolicyNames.Lending.ReviewApplications)]
    [ProducesResponseType(typeof(ApiResponse<LoanApplicationDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Review(
        Guid id,
        [FromBody] ReviewApplicationRequest request,
        CancellationToken cancellationToken)
    {
        LogReviewingApplication(id, request.Approve);
        var command = new ReviewApplicationCommand(
            id,
            request.Approve,
            request.Notes,
            request.RejectionReason,
            request.ApprovedAmount,
            request.ApprovedTenureMonths,
            request.ApprovalConditions);

        var result = await _mediator.Send(command, cancellationToken);
        if (!result.IsSuccess)
            return BadRequest(ApiResponse<object>.Fail(result.Error!));

        var message = request.Approve ? "Application approved" : "Application rejected";
        return Ok(ApiResponse<LoanApplicationDetailDto>.Ok(result.Value!, message));
    }

    /// <summary>
    /// Streams the content of a document attached to a loan application so
    /// the reviewing admin can inspect the uploaded file.
    /// Requires: <see cref="AdminPolicyNames.Lending.ReviewDocuments"/>.
    /// </summary>
    /// <param name="applicationId">Loan application ID (route context).</param>
    /// <param name="documentId">Document ID to download.</param>
    /// <response code="200">File stream with the stored Content-Type.</response>
    /// <response code="404">Document not found or file missing from storage.</response>
    [HttpGet("{applicationId:guid}/documents/{documentId:guid}/download")]
    [Authorize(Policy = AdminPolicyNames.Lending.ReviewDocuments)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DownloadDocument(
        Guid applicationId,
        Guid documentId,
        CancellationToken cancellationToken)
    {
        LogDownloadingApplicationDocument(documentId, applicationId);
        var result = await _mediator.Send(
            new GetAdminDocumentContentQuery(
                documentId,
                ExpectedOwnerType: DocumentOwnerType.LoanApplication,
                ExpectedOwnerId: applicationId),
            cancellationToken);

        if (!result.IsSuccess)
            return NotFound(ApiResponse<object>.Fail(result.Error!));

        var content = result.Value!;
        var disposition = new ContentDispositionHeaderValue(
            IsInlineContentType(content.ContentType) ? "inline" : "attachment");
        disposition.SetHttpFileName(content.FileName);
        Response.Headers.ContentDisposition = disposition.ToString();

        // NOTE: do NOT set FileDownloadName — it would force an attachment
        // Content-Disposition via the MVC file-result executor, overriding the
        // inline header set above for images/PDFs.
        return new FileStreamResult(content.Content, content.ContentType)
        {
            EnableRangeProcessing = true,
        };
    }

    private static bool IsInlineContentType(string contentType) =>
        contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)
        || string.Equals(contentType, "application/pdf", StringComparison.OrdinalIgnoreCase);

    #region Logging

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Admin getting application queue — page {Page}, size {Size}, status {Status}")]
    private partial void LogGettingQueue(int page, int size, ApplicationStatus? status);

    [LoggerMessage(Level = LogLevel.Information, Message = "Admin getting application detail for {ApplicationId}")]
    private partial void LogGettingDetail(Guid applicationId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Admin picking up application {ApplicationId}")]
    private partial void LogPickingUp(Guid applicationId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Admin reviewing application {ApplicationId}, approve={Approve}")]
    private partial void LogReviewingApplication(Guid applicationId, bool approve);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Admin downloading document {DocumentId} for application {ApplicationId}")]
    private partial void LogDownloadingApplicationDocument(Guid documentId, Guid applicationId);

    #endregion
}
