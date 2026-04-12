using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Commands.Document;

/// <summary>Handles admin document verification.</summary>
public class VerifyDocumentCommandHandler
    : BaseCommandHandler, IRequestHandler<VerifyDocumentCommand, Result<DocumentDto>>
{
    private readonly IUnitOfWork _unitOfWork;

    public VerifyDocumentCommandHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<VerifyDocumentCommandHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<DocumentDto>> Handle(
        VerifyDocumentCommand request,
        CancellationToken cancellationToken)
    {
        var adminId = GetCurrentUserId("verify document").ToString();

        var document = await _unitOfWork.Documents.GetByIdAsync(request.DocumentId, cancellationToken);
        if (document is null)
            return Result<DocumentDto>.Failure("Document not found.");

        try
        {
            document.Verify(adminId);
        }
        catch (InvalidOperationException ex)
        {
            return Result<DocumentDto>.Failure(ex.Message);
        }

        await _unitOfWork.Documents.UpdateAsync(document, document.RowVersion, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        Logger.LogInformation("Document {DocId} verified by Admin {AdminId}", request.DocumentId, adminId);

        return Result<DocumentDto>.Success(document.ToDto());
    }
}
