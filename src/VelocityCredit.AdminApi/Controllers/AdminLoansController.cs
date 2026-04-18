using VelocityCredit.AdminApi.Authorization;
using VelocityCredit.Application.Lending.Commands.Document;
using VelocityCredit.Application.Lending.Commands.Loan;
using VelocityCredit.Application.Lending.Queries.Document;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;
using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace VelocityCredit.AdminApi.Controllers;

/// <summary>
/// Admin endpoints for loan disbursement and document verification.
/// Disbursement requires Administrator role.
/// Document review requires Administrator or Manager role.
/// </summary>
[ApiController]
[Route("api/v{version:apiVersion}/admin/loans")]
[ApiVersion("1.0")]
[Produces("application/json")]
public partial class AdminLoansController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ILogger<AdminLoansController> _logger;

    public AdminLoansController(IMediator mediator, ILogger<AdminLoansController> logger)
    {
        _mediator = mediator;
        _logger = logger;
    }

    /// <summary>
    /// Marks a sanctioned loan as disbursed.
    /// Transitions loan status: Sanctioned → Active.
    /// Generates the EMI repayment schedule on disbursement.
    /// Requires: Administrator role.
    /// </summary>
    /// <param name="loanId">Loan ID.</param>
    /// <param name="request">Optional disbursement transaction ID and timestamp.</param>
    /// <response code="200">Loan marked as disbursed.</response>
    /// <response code="400">Loan not in Sanctioned status or validation error.</response>
    /// <response code="404">Loan not found.</response>
    [HttpPost("{loanId:guid}/disburse")]
    [Authorize(Policy = AdminPolicyNames.Lending.DisburseLoan)]
    [ProducesResponseType(typeof(ApiResponse<LoanDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Disburse(
        Guid loanId,
        [FromBody] MarkLoanDisbursedRequest request,
        CancellationToken cancellationToken)
    {
        LogDisbursingLoan(loanId);
        var command = new MarkLoanDisbursedCommand(
            loanId,
            request.DisbursementTransactionId,
            request.DisbursedAt ?? DateTime.UtcNow);

        var result = await _mediator.Send(command, cancellationToken);
        if (!result.IsSuccess)
        {
            if (result.Error!.Contains("not found", StringComparison.OrdinalIgnoreCase))
                return NotFound(ApiResponse<object>.Fail(result.Error!));

            return BadRequest(ApiResponse<object>.Fail(result.Error!));
        }

        LogLoanDisbursed(loanId);
        return Ok(ApiResponse<LoanDetailDto>.Ok(result.Value!, "Loan marked as disbursed"));
    }

    // ── Document verification ─────────────────────────────────────────────────

    /// <summary>
    /// Verifies a document submitted as part of a loan application.
    /// Transitions document status: Pending → Verified.
    /// Requires: Administrator or Manager role.
    /// </summary>
    /// <param name="loanId">Loan ID (for route context; ownership enforced in handler).</param>
    /// <param name="documentId">Document ID to verify.</param>
    /// <response code="200">Document verified.</response>
    /// <response code="400">Document not in Pending status.</response>
    /// <response code="404">Document not found.</response>
    [HttpPost("{loanId:guid}/documents/{documentId:guid}/verify")]
    [Authorize(Policy = AdminPolicyNames.Lending.ReviewDocuments)]
    [ProducesResponseType(typeof(ApiResponse<DocumentDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> VerifyDocument(
        Guid loanId,
        Guid documentId,
        CancellationToken cancellationToken)
    {
        LogVerifyingDocument(documentId, loanId);
        var result = await _mediator.Send(new VerifyDocumentCommand(documentId), cancellationToken);
        if (!result.IsSuccess)
        {
            if (result.Error!.Contains("not found", StringComparison.OrdinalIgnoreCase))
                return NotFound(ApiResponse<object>.Fail(result.Error!));

            return BadRequest(ApiResponse<object>.Fail(result.Error!));
        }

        return Ok(ApiResponse<DocumentDto>.Ok(result.Value!, "Document verified"));
    }

    /// <summary>
    /// Rejects a document with a reason.
    /// Transitions document status: Pending → Rejected.
    /// Requires: Administrator or Manager role.
    /// </summary>
    /// <param name="loanId">Loan ID (for route context; ownership enforced in handler).</param>
    /// <param name="documentId">Document ID to reject.</param>
    /// <param name="request">Rejection reason (required).</param>
    /// <response code="200">Document rejected.</response>
    /// <response code="400">Document not in Pending status or missing rejection reason.</response>
    /// <response code="404">Document not found.</response>
    [HttpPost("{loanId:guid}/documents/{documentId:guid}/reject")]
    [Authorize(Policy = AdminPolicyNames.Lending.ReviewDocuments)]
    [ProducesResponseType(typeof(ApiResponse<DocumentDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RejectDocument(
        Guid loanId,
        Guid documentId,
        [FromBody] RejectDocumentRequest request,
        CancellationToken cancellationToken)
    {
        LogRejectingDocument(documentId, loanId);
        var result = await _mediator.Send(
            new RejectDocumentCommand(documentId, request.RejectionReason), cancellationToken);
        if (!result.IsSuccess)
        {
            if (result.Error!.Contains("not found", StringComparison.OrdinalIgnoreCase))
                return NotFound(ApiResponse<object>.Fail(result.Error!));

            return BadRequest(ApiResponse<object>.Fail(result.Error!));
        }

        return Ok(ApiResponse<DocumentDto>.Ok(result.Value!, "Document rejected"));
    }

    /// <summary>
    /// Streams the content of a document attached to a loan application so
    /// that the reviewing admin can inspect the uploaded file.
    /// Requires: <see cref="AdminPolicyNames.Lending.ReviewDocuments"/>.
    /// </summary>
    /// <param name="loanId">Loan ID (route context — ownership validated in handler).</param>
    /// <param name="documentId">Document ID to download.</param>
    /// <response code="200">File stream with the stored Content-Type.</response>
    /// <response code="404">Document not found or file missing from storage.</response>
    [HttpGet("{loanId:guid}/documents/{documentId:guid}/download")]
    [Authorize(Policy = AdminPolicyNames.Lending.ReviewDocuments)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DownloadDocument(
        Guid loanId,
        Guid documentId,
        CancellationToken cancellationToken)
    {
        LogDownloadingDocument(documentId, loanId);
        var result = await _mediator.Send(
            new GetAdminLoanDocumentContentQuery(loanId, documentId), cancellationToken);

        if (!result.IsSuccess)
            return NotFound(ApiResponse<object>.Fail(result.Error!));

        var content = result.Value!;
        var disposition = new ContentDispositionHeaderValue(
            IsInlineContentType(content.ContentType) ? "inline" : "attachment");
        disposition.SetHttpFileName(content.FileName);
        Response.Headers.ContentDisposition = disposition.ToString();

        // NOTE: do NOT set FileDownloadName — MVC's file-result executor would
        // emit its own Content-Disposition: attachment header and override the
        // inline disposition set above for images/PDFs.
        return new FileStreamResult(content.Content, content.ContentType)
        {
            EnableRangeProcessing = true,
        };
    }

    private static bool IsInlineContentType(string contentType) =>
        contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)
        || string.Equals(contentType, "application/pdf", StringComparison.OrdinalIgnoreCase);

    #region Logging

    [LoggerMessage(Level = LogLevel.Information, Message = "Admin disbursing loan {LoanId}")]
    private partial void LogDisbursingLoan(Guid loanId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Loan {LoanId} marked as disbursed")]
    private partial void LogLoanDisbursed(Guid loanId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Admin verifying document {DocumentId} for loan {LoanId}")]
    private partial void LogVerifyingDocument(Guid documentId, Guid loanId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Admin rejecting document {DocumentId} for loan {LoanId}")]
    private partial void LogRejectingDocument(Guid documentId, Guid loanId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Admin downloading document {DocumentId} for loan {LoanId}")]
    private partial void LogDownloadingDocument(Guid documentId, Guid loanId);

    #endregion
}
