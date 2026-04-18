using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Lending.Queries.Document;

/// <summary>
/// Resolves a loan to its originating <c>LoanApplication.Id</c>, then defers to
/// <see cref="GetAdminDocumentContentQuery"/> with that application id as the
/// expected owner — so the shared ownership check in
/// <see cref="GetAdminDocumentContentQueryHandler"/> will reject any document
/// that is not attached to this loan's application.
/// </summary>
public sealed class GetAdminLoanDocumentContentQueryHandler
    : IRequestHandler<GetAdminLoanDocumentContentQuery, Result<DocumentContentResult>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMediator _mediator;
    private readonly ILogger<GetAdminLoanDocumentContentQueryHandler> _logger;

    public GetAdminLoanDocumentContentQueryHandler(
        IUnitOfWork unitOfWork,
        IMediator mediator,
        ILogger<GetAdminLoanDocumentContentQueryHandler> logger)
    {
        _unitOfWork = unitOfWork;
        _mediator = mediator;
        _logger = logger;
    }

    public async Task<Result<DocumentContentResult>> Handle(
        GetAdminLoanDocumentContentQuery request,
        CancellationToken cancellationToken)
    {
        var loan = await _unitOfWork.Loans.GetByIdAsync(request.LoanId, cancellationToken);
        if (loan is null)
        {
            _logger.LogWarning(
                "Admin requested document {DocumentId} under loan {LoanId}, but loan was not found.",
                request.DocumentId, request.LoanId);
            return Result<DocumentContentResult>.Failure("Document not found.");
        }

        return await _mediator.Send(
            new GetAdminDocumentContentQuery(
                request.DocumentId,
                ExpectedOwnerType: DocumentOwnerType.LoanApplication,
                ExpectedOwnerId: loan.ApplicationId),
            cancellationToken);
    }
}
