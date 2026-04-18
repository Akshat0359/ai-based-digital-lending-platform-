using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;

namespace VelocityCredit.Application.Lending.Queries.Document;

/// <summary>
/// Streams the content of a document for an admin reviewer.
/// The admin authorization policy is enforced at the controller level
/// (see AdminLoansController / AdminBorrowersController).
/// </summary>
public sealed class GetAdminDocumentContentQueryHandler
    : IRequestHandler<GetAdminDocumentContentQuery, Result<DocumentContentResult>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDocumentStorageService _storage;
    private readonly ILogger<GetAdminDocumentContentQueryHandler> _logger;

    public GetAdminDocumentContentQueryHandler(
        IUnitOfWork unitOfWork,
        IDocumentStorageService storage,
        ILogger<GetAdminDocumentContentQueryHandler> logger)
    {
        _unitOfWork = unitOfWork;
        _storage = storage;
        _logger = logger;
    }

    public async Task<Result<DocumentContentResult>> Handle(
        GetAdminDocumentContentQuery request,
        CancellationToken cancellationToken)
    {
        var document = await _unitOfWork.Documents.GetByIdAsync(request.DocumentId, cancellationToken);
        if (document is null)
            return Result<DocumentContentResult>.Failure("Document not found.");

        // When the caller supplies an expected owner (from a route such as
        // /admin/borrowers/{id}/documents/{docId}/download), enforce that the
        // document actually belongs under that route. Cross-scope attempts are
        // reported as not-found to avoid leaking document IDs across admins'
        // review contexts.
        if (request.ExpectedOwnerType is { } expectedType &&
            request.ExpectedOwnerId is { } expectedOwnerId &&
            (document.OwnerType != expectedType || document.OwnerId != expectedOwnerId))
        {
            _logger.LogWarning(
                "Admin requested document {DocumentId} under {ExpectedOwnerType}/{ExpectedOwnerId}, "
                + "but document belongs to {ActualOwnerType}/{ActualOwnerId}. Treating as not-found.",
                document.Id, expectedType, expectedOwnerId,
                document.OwnerType, document.OwnerId);
            return Result<DocumentContentResult>.Failure("Document not found.");
        }

        if (!await _storage.ExistsAsync(document.StoragePath, cancellationToken))
        {
            _logger.LogWarning(
                "Document metadata exists for {DocumentId} but file is missing at {StoragePath}",
                document.Id, document.StoragePath);
            return Result<DocumentContentResult>.Failure("Document file is missing from storage.");
        }

        var stream = await _storage.DownloadAsync(document.StoragePath, cancellationToken);

        return Result<DocumentContentResult>.Success(new DocumentContentResult
        {
            Content = stream,
            FileName = document.FileName,
            ContentType = string.IsNullOrWhiteSpace(document.ContentType)
                ? "application/octet-stream"
                : document.ContentType,
            FileSizeBytes = document.FileSizeBytes,
        });
    }
}
