using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Commands.Document;

/// <summary>Handles admin document rejection.</summary>
public class RejectDocumentCommandHandler
    : BaseCommandHandler, IRequestHandler<RejectDocumentCommand, Result<DocumentDto>>
{
    private readonly IUnitOfWork _unitOfWork;

    public RejectDocumentCommandHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<RejectDocumentCommandHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<DocumentDto>> Handle(
        RejectDocumentCommand request,
        CancellationToken cancellationToken)
    {
        var adminId = GetCurrentUserId("reject document").ToString();

        if (string.IsNullOrWhiteSpace(request.RejectionReason))
            return Result<DocumentDto>.Failure("Rejection reason is required.");

        var document = await _unitOfWork.Documents.GetByIdAsync(request.DocumentId, cancellationToken);
        if (document is null)
            return Result<DocumentDto>.Failure("Document not found.");

        try
        {
            document.Reject(adminId, request.RejectionReason);
        }
        catch (ArgumentException ex)
        {
            return Result<DocumentDto>.Failure(ex.Message);
        }

        await _unitOfWork.Documents.UpdateAsync(document, document.RowVersion, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        Logger.LogInformation("Document {DocId} rejected by Admin {AdminId}. Reason: {Reason}",
            request.DocumentId, adminId, request.RejectionReason);

        return Result<DocumentDto>.Success(document.ToDto());
    }
}
