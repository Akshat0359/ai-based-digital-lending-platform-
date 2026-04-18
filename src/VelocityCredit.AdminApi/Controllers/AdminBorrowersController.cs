using VelocityCredit.AdminApi.Authorization;
using VelocityCredit.Application.Lending.Commands.Borrower;
using VelocityCredit.Application.Lending.Queries.Borrower;
using VelocityCredit.Application.Lending.Queries.Document;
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
/// Admin endpoints for borrower KYC review.
/// Read endpoints require the <see cref="AdminPolicyNames.Lending.ViewBorrowers"/>
/// policy; verify / reject actions additionally require
/// <see cref="AdminPolicyNames.Lending.ReviewKyc"/>.
/// </summary>
[ApiController]
[Route("api/v{version:apiVersion}/admin/borrowers")]
[ApiVersion("1.0")]
[Authorize]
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
    /// Returns a paged list of borrowers for the admin KYC queue, with optional
    /// status filter and free-text search across name / email / phone / PAN.
    /// </summary>
    /// <response code="200">Paged list of borrower summaries.</response>
    [HttpGet]
    [Authorize(Policy = AdminPolicyNames.Lending.ViewBorrowers)]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<BorrowerSummaryDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetBorrowers(
        [FromQuery] KycStatus? kycStatus = null,
        [FromQuery] string? search = null,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        pageNumber = Math.Max(1, pageNumber);
        pageSize = Math.Clamp(pageSize, 1, 100);

        LogGettingBorrowerQueue(kycStatus, pageNumber, pageSize);

        var result = await _mediator.Send(
            new GetAdminBorrowerQueueQuery(kycStatus, search, pageNumber, pageSize),
            cancellationToken);

        return Ok(ApiResponse<PagedResult<BorrowerSummaryDto>>.Ok(
            result, "Borrowers retrieved successfully"));
    }

    /// <summary>
    /// Returns the full borrower profile for a single borrower (admin view).
    /// </summary>
    /// <param name="borrowerId">Borrower ID.</param>
    /// <response code="200">Borrower profile.</response>
    /// <response code="404">Borrower not found.</response>
    [HttpGet("{borrowerId:guid}")]
    [Authorize(Policy = AdminPolicyNames.Lending.ViewBorrowers)]
    [ProducesResponseType(typeof(ApiResponse<BorrowerProfileDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetBorrower(Guid borrowerId, CancellationToken cancellationToken)
    {
        LogGettingBorrower(borrowerId);
        var result = await _mediator.Send(new GetAdminBorrowerByIdQuery(borrowerId), cancellationToken);
        if (!result.IsSuccess)
        {
            if (result.Error!.Contains("not found", StringComparison.OrdinalIgnoreCase))
                return NotFound(ApiResponse<object>.Fail(result.Error!));

            return BadRequest(ApiResponse<object>.Fail(result.Error!));
        }

        return Ok(ApiResponse<BorrowerProfileDto>.Ok(result.Value!, "Borrower retrieved successfully"));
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
    [Authorize(Policy = AdminPolicyNames.Lending.ReviewKyc)]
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
    [Authorize(Policy = AdminPolicyNames.Lending.ReviewKyc)]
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

    // ── KYC / Borrower documents ─────────────────────────────────────────────

    /// <summary>
    /// Lists every document uploaded by a borrower (typically PAN / Aadhaar KYC
    /// documents) so an admin can review them alongside the borrower profile.
    /// Requires: <see cref="AdminPolicyNames.Lending.ViewBorrowers"/>.
    /// </summary>
    /// <param name="borrowerId">Borrower ID.</param>
    /// <response code="200">List of document metadata (newest first).</response>
    [HttpGet("{borrowerId:guid}/documents")]
    [Authorize(Policy = AdminPolicyNames.Lending.ViewBorrowers)]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<DocumentDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetBorrowerDocuments(
        Guid borrowerId, CancellationToken cancellationToken)
    {
        LogGettingBorrowerDocuments(borrowerId);
        var result = await _mediator.Send(
            new GetBorrowerDocumentsQuery(borrowerId), cancellationToken);

        if (!result.IsSuccess)
            return BadRequest(ApiResponse<object>.Fail(result.Error!));

        return Ok(ApiResponse<IReadOnlyList<DocumentDto>>.Ok(
            result.Value!, "Documents retrieved successfully"));
    }

    /// <summary>
    /// Streams the content of a KYC / borrower-owned document so the admin
    /// reviewer can inspect the uploaded file (e.g. PAN card, Aadhaar).
    /// Requires: <see cref="AdminPolicyNames.Lending.ViewBorrowers"/>.
    /// </summary>
    /// <param name="borrowerId">Borrower ID (route context).</param>
    /// <param name="documentId">Document ID to download.</param>
    /// <response code="200">File stream with the stored Content-Type.</response>
    /// <response code="404">Document not found or file missing from storage.</response>
    [HttpGet("{borrowerId:guid}/documents/{documentId:guid}/download")]
    [Authorize(Policy = AdminPolicyNames.Lending.ViewBorrowers)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DownloadBorrowerDocument(
        Guid borrowerId,
        Guid documentId,
        CancellationToken cancellationToken)
    {
        LogDownloadingBorrowerDocument(documentId, borrowerId);
        var result = await _mediator.Send(
            new GetAdminDocumentContentQuery(
                documentId,
                ExpectedOwnerType: DocumentOwnerType.Borrower,
                ExpectedOwnerId: borrowerId),
            cancellationToken);

        if (!result.IsSuccess)
            return NotFound(ApiResponse<object>.Fail(result.Error!));

        var content = result.Value!;
        var disposition = new ContentDispositionHeaderValue(
            IsInlineContentType(content.ContentType) ? "inline" : "attachment");
        disposition.SetHttpFileName(content.FileName);
        Response.Headers.ContentDisposition = disposition.ToString();

        // NOTE: do NOT set FileDownloadName here — MVC's file-result executor
        // uses it to emit its own Content-Disposition: attachment header,
        // which would override the inline disposition set above for images/PDFs.
        return new FileStreamResult(content.Content, content.ContentType)
        {
            EnableRangeProcessing = true,
        };
    }

    private static bool IsInlineContentType(string contentType) =>
        contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)
        || string.Equals(contentType, "application/pdf", StringComparison.OrdinalIgnoreCase);

    #region Logging

    [LoggerMessage(Level = LogLevel.Information, Message = "Admin verifying KYC for borrower {BorrowerId}")]
    private partial void LogVerifyingKyc(Guid borrowerId);

    [LoggerMessage(Level = LogLevel.Information, Message = "KYC verified for borrower {BorrowerId}")]
    private partial void LogKycVerified(Guid borrowerId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Admin rejecting KYC for borrower {BorrowerId}")]
    private partial void LogRejectingKyc(Guid borrowerId);

    [LoggerMessage(Level = LogLevel.Information, Message = "KYC rejected for borrower {BorrowerId}")]
    private partial void LogKycRejected(Guid borrowerId);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Admin getting borrower queue (status={KycStatus}, page={Page}, size={Size})")]
    private partial void LogGettingBorrowerQueue(KycStatus? kycStatus, int page, int size);

    [LoggerMessage(Level = LogLevel.Information, Message = "Admin getting borrower {BorrowerId}")]
    private partial void LogGettingBorrower(Guid borrowerId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Admin listing documents for borrower {BorrowerId}")]
    private partial void LogGettingBorrowerDocuments(Guid borrowerId);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Admin downloading document {DocumentId} for borrower {BorrowerId}")]
    private partial void LogDownloadingBorrowerDocument(Guid documentId, Guid borrowerId);

    #endregion
}
