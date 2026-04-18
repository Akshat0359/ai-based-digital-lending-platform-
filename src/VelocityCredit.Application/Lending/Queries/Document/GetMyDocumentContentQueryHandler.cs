using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Lending.Queries.Document;

/// <summary>
/// Streams the content of a document owned by the currently authenticated
/// borrower. Enforces ownership:
/// <list type="bullet">
///   <item><c>OwnerType == Borrower</c>: document's OwnerId must match the
///     current user's Borrower.Id.</item>
///   <item><c>OwnerType == LoanApplication</c>: the loan application must
///     belong to the current user's Borrower.Id.</item>
/// </list>
/// A mismatch or missing borrower profile returns a "not found" failure
/// (not "unauthorized") to avoid leaking document existence to unrelated users.
/// </summary>
public sealed class GetMyDocumentContentQueryHandler
    : BaseCommandHandler,
      IRequestHandler<GetMyDocumentContentQuery, Result<DocumentContentResult>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDocumentStorageService _storage;

    public GetMyDocumentContentQueryHandler(
        IUnitOfWork unitOfWork,
        IDocumentStorageService storage,
        ICurrentUser currentUser,
        ILogger<GetMyDocumentContentQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
        _storage = storage;
    }

    public async Task<Result<DocumentContentResult>> Handle(
        GetMyDocumentContentQuery request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId("download document");

        var document = await _unitOfWork.Documents.GetByIdAsync(request.DocumentId, cancellationToken);
        if (document is null)
            return Result<DocumentContentResult>.Failure("Document not found.");

        var borrower = await _unitOfWork.Borrowers.GetByUserIdAsync(userId, cancellationToken);
        if (borrower is null)
        {
            Logger.LogWarning(
                "User {UserId} attempted to download document {DocumentId} without a borrower profile",
                userId, request.DocumentId);
            return Result<DocumentContentResult>.Failure("Document not found.");
        }

        var owns = document.OwnerType switch
        {
            DocumentOwnerType.Borrower => document.OwnerId == borrower.Id,
            DocumentOwnerType.LoanApplication => await IsLoanApplicationOwnedByAsync(
                document.OwnerId, borrower.Id, cancellationToken),
            _ => false,
        };

        if (!owns)
        {
            Logger.LogWarning(
                "User {UserId} (borrower {BorrowerId}) attempted to download document {DocumentId} owned by {OwnerType} {OwnerId}",
                userId, borrower.Id, document.Id, document.OwnerType, document.OwnerId);
            return Result<DocumentContentResult>.Failure("Document not found.");
        }

        if (!await _storage.ExistsAsync(document.StoragePath, cancellationToken))
        {
            Logger.LogWarning(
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

    private async Task<bool> IsLoanApplicationOwnedByAsync(
        Guid applicationId, Guid borrowerId, CancellationToken cancellationToken)
    {
        var application = await _unitOfWork.LoanApplications.GetByIdAsync(applicationId, cancellationToken);
        return application is not null && application.BorrowerId == borrowerId;
    }
}
