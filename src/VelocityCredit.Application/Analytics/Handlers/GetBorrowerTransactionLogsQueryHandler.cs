using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Analytics.Queries;
using VelocityCredit.Application.Common;

namespace VelocityCredit.Application.Analytics.Handlers;

/// <summary>Admin handler: returns a paged list of transaction logs for a specific borrower.</summary>
public class GetBorrowerTransactionLogsQueryHandler
    : BaseCommandHandler, IRequestHandler<GetBorrowerTransactionLogsQuery, Result<PagedTransactionLogResult>>
{
    private readonly IUnitOfWork _unitOfWork;

    public GetBorrowerTransactionLogsQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<GetBorrowerTransactionLogsQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<PagedTransactionLogResult>> Handle(
        GetBorrowerTransactionLogsQuery request,
        CancellationToken cancellationToken)
    {
        var borrower = await _unitOfWork.Borrowers.GetByIdAsync(request.BorrowerId, cancellationToken);
        if (borrower is null)
            return Result<PagedTransactionLogResult>.Failure("Borrower not found");

        var (items, totalCount) = await _unitOfWork.TransactionLogs.GetByUserIdAsync(
            borrower.UserId, request.PageNumber, request.PageSize, cancellationToken);

        var dtos = items.Select(l => l.ToSummaryDto()).ToList();

        return Result<PagedTransactionLogResult>.Success(
            new PagedTransactionLogResult(dtos, totalCount, request.PageNumber, request.PageSize));
    }
}
