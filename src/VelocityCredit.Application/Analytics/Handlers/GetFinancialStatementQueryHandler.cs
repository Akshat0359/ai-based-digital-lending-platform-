using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Analytics.Queries;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Analytics;

namespace VelocityCredit.Application.Analytics.Handlers;

/// <summary>Returns the full financial statement for a transaction log.</summary>
public class GetFinancialStatementQueryHandler
    : BaseCommandHandler, IRequestHandler<GetFinancialStatementQuery, Result<FinancialStatementDto>>
{
    private readonly IUnitOfWork _unitOfWork;

    public GetFinancialStatementQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<GetFinancialStatementQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<FinancialStatementDto>> Handle(
        GetFinancialStatementQuery request,
        CancellationToken cancellationToken)
    {
        GetCurrentUserId("get financial statement");

        var statement = await _unitOfWork.FinancialStatements.GetByTransactionLogIdAsync(
            request.TransactionLogId, cancellationToken);

        if (statement is null)
            return Result<FinancialStatementDto>.Failure(
                "Financial statement not found for the specified transaction log.");

        return Result<FinancialStatementDto>.Success(statement.ToDto());
    }
}
