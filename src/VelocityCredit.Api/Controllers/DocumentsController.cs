using VelocityCredit.Api.Authorization;
using VelocityCredit.Application.Lending.Commands.Document;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;
using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace VelocityCredit.Api.Controllers;

/// <summary>
/// Document upload and download endpoints.
/// Upload accepts multipart/form-data; download streams the file with correct Content-Type.
/// All endpoints require authentication; ownership is enforced in the CQRS handlers.
/// </summary>
[ApiController]
[Route("api/v{version:apiVersion}/documents")]
[ApiVersion("1.0")]
[Authorize(Policy = PolicyNames.Documents.ManageOwn)]
[Produces("application/json")]
public partial class DocumentsController : ControllerBase
{
    private const long MaxFileSizeBytes = 5 * 1024 * 1024; // 5 MB

    private readonly IMediator _mediator;
    private readonly ILogger<DocumentsController> _logger;

    public DocumentsController(IMediator mediator, ILogger<DocumentsController> logger)
    {
        _mediator = mediator;
        _logger = logger;
    }

    /// <summary>
    /// Uploads a document for a loan application or borrower profile.
    /// Accepts multipart/form-data. File is validated by magic bytes (not just MIME header).
    /// Allowed types: PDF, JPEG, PNG. Maximum size: 5 MB.
    /// </summary>
    /// <param name="file">The file to upload.</param>
    /// <param name="ownerId">ID of the owning entity (borrower or application).</param>
    /// <param name="ownerType">Owner type: "Borrower" or "LoanApplication".</param>
    /// <param name="documentType">Document type enum value.</param>
    /// <response code="201">Document uploaded and metadata stored.</response>
    /// <response code="400">Validation error (invalid type, size, or missing file).</response>
    /// <response code="413">File exceeds the 5 MB limit.</response>
    /// <response code="415">File type not allowed.</response>
    [HttpPost("upload")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(ApiResponse<DocumentDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status415UnsupportedMediaType)]
    public async Task<IActionResult> Upload(
        IFormFile file,
        [FromForm] Guid ownerId,
        [FromForm] DocumentOwnerType ownerType,
        [FromForm] DocumentType documentType,
        CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
            return BadRequest(ApiResponse<object>.Fail("No file was provided"));

        if (file.Length > MaxFileSizeBytes)
            return StatusCode(StatusCodes.Status413PayloadTooLarge,
                ApiResponse<object>.Fail("File size must not exceed 5 MB"));

        LogUploadingDocument(ownerId, ownerType, documentType, file.Length);

        var command = new UploadDocumentCommand(
            ownerId,
            ownerType,
            documentType,
            file.FileName,
            file.ContentType,
            file.OpenReadStream(),
            file.Length);

        var result = await _mediator.Send(command, cancellationToken);
        if (!result.IsSuccess)
        {
            // Map specific errors to appropriate HTTP status codes
            return result.Error!.Contains("not allowed", StringComparison.OrdinalIgnoreCase)
                ? StatusCode(StatusCodes.Status415UnsupportedMediaType,
                    ApiResponse<object>.Fail(result.Error!))
                : BadRequest(ApiResponse<object>.Fail(result.Error!));
        }

        LogDocumentUploaded(result.Value!.Id);
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse<DocumentDto>.Ok(result.Value!, "Document uploaded successfully"));
    }

    #region Logging

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Uploading document for owner {OwnerId} ({OwnerType}), type {DocumentType}, size {Size} bytes")]
    private partial void LogUploadingDocument(
        Guid ownerId, DocumentOwnerType ownerType, DocumentType documentType, long size);

    [LoggerMessage(Level = LogLevel.Information, Message = "Document uploaded with ID {DocumentId}")]
    private partial void LogDocumentUploaded(Guid documentId);

    #endregion
}
