using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Lending.Queries.Document;

/// <summary>
/// Returns metadata for a document owned by the currently authenticated
/// borrower. Ownership enforcement mirrors
/// <see cref="GetMyDocumentContentQueryHandler"/>.
/// </summary>
public sealed class GetMyDocumentMetadataQueryHandler
    : BaseCommandHandler,
      IRequestHandler<GetMyDocumentMetadataQuery, Result<DocumentDto>>
{
    private readonly IUnitOfWork _unitOfWork;

    public GetMyDocumentMetadataQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<GetMyDocumentMetadataQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<DocumentDto>> Handle(
        GetMyDocumentMetadataQuery request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId("get document metadata");

        var document = await _unitOfWork.Documents.GetByIdAsync(request.DocumentId, cancellationToken);
        if (document is null)
            return Result<DocumentDto>.Failure("Document not found.");

        var borrower = await _unitOfWork.Borrowers.GetByUserIdAsync(userId, cancellationToken);
        if (borrower is null)
            return Result<DocumentDto>.Failure("Document not found.");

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
                "User {UserId} (borrower {BorrowerId}) attempted to access metadata for document {DocumentId}",
                userId, borrower.Id, document.Id);
            return Result<DocumentDto>.Failure("Document not found.");
        }

        return Result<DocumentDto>.Success(document.ToDto());
    }

    private async Task<bool> IsLoanApplicationOwnedByAsync(
        Guid applicationId, Guid borrowerId, CancellationToken cancellationToken)
    {
        var application = await _unitOfWork.LoanApplications.GetByIdAsync(applicationId, cancellationToken);
        return application is not null && application.BorrowerId == borrowerId;
    }
}
