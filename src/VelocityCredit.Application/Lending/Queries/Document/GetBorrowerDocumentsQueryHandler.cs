using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Lending.Queries.Document;

/// <summary>
/// Returns every document owned by a borrower (KYC documents — owner type
/// <see cref="DocumentOwnerType.Borrower"/>) for the admin KYC review UI.
/// </summary>
public sealed class GetBorrowerDocumentsQueryHandler
    : IRequestHandler<GetBorrowerDocumentsQuery, Result<IReadOnlyList<DocumentDto>>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<GetBorrowerDocumentsQueryHandler> _logger;

    public GetBorrowerDocumentsQueryHandler(
        IUnitOfWork unitOfWork,
        ILogger<GetBorrowerDocumentsQueryHandler> logger)
    {
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<Result<IReadOnlyList<DocumentDto>>> Handle(
        GetBorrowerDocumentsQuery request,
        CancellationToken cancellationToken)
    {
        if (request.BorrowerId == Guid.Empty)
            return Result<IReadOnlyList<DocumentDto>>.Failure("BorrowerId is required.");

        var documents = await _unitOfWork.Documents.GetByOwnerAsync(
            request.BorrowerId, DocumentOwnerType.Borrower, cancellationToken);

        var dtos = documents
            .OrderByDescending(d => d.CreatedAtUtc)
            .Select(d => d.ToDto())
            .ToList();

        _logger.LogDebug(
            "Listed {Count} document(s) for borrower {BorrowerId}",
            dtos.Count, request.BorrowerId);

        return Result<IReadOnlyList<DocumentDto>>.Success(dtos);
    }
}
