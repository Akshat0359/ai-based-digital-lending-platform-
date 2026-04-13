using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Analytics.Queries;
using VelocityCredit.Application.Common;

namespace VelocityCredit.Application.Analytics.Handlers;

/// <summary>Returns a paged list of the current user's transaction logs.</summary>
public class GetTransactionLogsQueryHandler
    : BaseCommandHandler, IRequestHandler<GetTransactionLogsQuery, Result<PagedTransactionLogResult>>
{
    private readonly IUnitOfWork _unitOfWork;

    public GetTransactionLogsQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<GetTransactionLogsQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<PagedTransactionLogResult>> Handle(
        GetTransactionLogsQuery request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId("get transaction logs");

        var (items, totalCount) = await _unitOfWork.TransactionLogs.GetByUserIdAsync(
            userId, request.PageNumber, request.PageSize, cancellationToken);

        var dtos = items.Select(l => l.ToSummaryDto()).ToList();

        return Result<PagedTransactionLogResult>.Success(
            new PagedTransactionLogResult(dtos, totalCount, request.PageNumber, request.PageSize));
    }
}
