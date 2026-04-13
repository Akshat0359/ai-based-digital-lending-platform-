using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Analytics.Queries;
using VelocityCredit.Application.Common;

namespace VelocityCredit.Application.Analytics.Handlers;

/// <summary>Returns paged transaction records for a log, with optional filtering.</summary>
public class GetTransactionRecordsQueryHandler
    : BaseCommandHandler, IRequestHandler<GetTransactionRecordsQuery, Result<PagedTransactionRecordResult>>
{
    private readonly IUnitOfWork _unitOfWork;

    public GetTransactionRecordsQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<GetTransactionRecordsQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<PagedTransactionRecordResult>> Handle(
        GetTransactionRecordsQuery request,
        CancellationToken cancellationToken)
    {
        GetCurrentUserId("get transaction records");

        var (items, totalCount) = await _unitOfWork.TransactionRecords.GetByLogIdAsync(
            request.TransactionLogId,
            request.Category,
            request.DateFrom,
            request.DateTo,
            request.Type,
            request.PageNumber,
            request.PageSize,
            cancellationToken);

        var dtos = items.Select(r => r.ToDto()).ToList();

        return Result<PagedTransactionRecordResult>.Success(
            new PagedTransactionRecordResult(dtos, totalCount, request.PageNumber, request.PageSize));
    }
}
