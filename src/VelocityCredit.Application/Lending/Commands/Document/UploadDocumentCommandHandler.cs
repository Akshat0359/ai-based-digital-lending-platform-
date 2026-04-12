using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Entities.Lending;

namespace VelocityCredit.Application.Lending.Commands.Document;

/// <summary>
/// Validates and uploads a document. Uses a compensating action pattern:
/// if the DB save fails after a successful storage upload, the file is deleted.
/// </summary>
public class UploadDocumentCommandHandler
    : BaseCommandHandler, IRequestHandler<UploadDocumentCommand, Result<DocumentDto>>
{
    private static readonly long MaxFileSizeBytes = 5 * 1024 * 1024; // 5 MB default

    private readonly IUnitOfWork _unitOfWork;
    private readonly IDocumentStorageService _storage;

    public UploadDocumentCommandHandler(
        IUnitOfWork unitOfWork,
        IDocumentStorageService storage,
        ICurrentUser currentUser,
        ILogger<UploadDocumentCommandHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
        _storage = storage;
    }

    public async Task<Result<DocumentDto>> Handle(
        UploadDocumentCommand request,
        CancellationToken cancellationToken)
    {
        GetCurrentUserId("upload document"); // Ensures user is authenticated

        // File size guard
        if (request.FileSizeBytes > MaxFileSizeBytes)
            return Result<DocumentDto>.Failure(
                $"File exceeds maximum allowed size of {MaxFileSizeBytes / 1024 / 1024} MB.");

        // Validate content type against allowed MIME types
        if (!AllowedMimeTypes.Contains(request.ContentType))
            return Result<DocumentDto>.Failure(
                $"Content type '{request.ContentType}' is not allowed. Allowed: PDF, JPEG, PNG.");

        string? storagePath = null;
        try
        {
            // Upload file — stored with UUID name (never original filename)
            storagePath = await _storage.UploadAsync(
                request.FileStream, request.FileName, request.ContentType, cancellationToken);

            var document = new Domain.Entities.Lending.Document
            {
                OwnerId = request.OwnerId,
                OwnerType = request.OwnerType,
                DocumentType = request.DocumentType,
                FileName = request.FileName,
                StoredFileName = Path.GetFileName(storagePath),
                ContentType = request.ContentType,
                FileSizeBytes = request.FileSizeBytes,
                StoragePath = storagePath,
            };

            var created = await _unitOfWork.Documents.AddAsync(document, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            Logger.LogInformation(
                "Document {DocType} uploaded for Owner {OwnerId} ({OwnerType}). Path: {Path}",
                request.DocumentType, request.OwnerId, request.OwnerType, storagePath);

            return Result<DocumentDto>.Success(created.ToDto());
        }
        catch (Exception ex)
        {
            // Compensating action: remove the uploaded file if DB save failed
            if (storagePath is not null)
            {
                try { await _storage.DeleteAsync(storagePath, CancellationToken.None); }
                catch (Exception deleteEx)
                {
                    Logger.LogError(deleteEx,
                        "Failed to delete orphaned file at {Path} after DB save failure", storagePath);
                }
            }

            Logger.LogError(ex, "Failed to upload document for Owner {OwnerId}", request.OwnerId);
            throw;
        }
    }

    private static readonly HashSet<string> AllowedMimeTypes =
    [
        "application/pdf",
        "image/jpeg",
        "image/png",
    ];
}
