using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Analytics.Queries;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Analytics;

namespace VelocityCredit.Application.Analytics.Handlers;

/// <summary>Returns income analysis derived from a transaction log's financial statement.</summary>
public class GetIncomeAnalysisQueryHandler
    : BaseCommandHandler, IRequestHandler<GetIncomeAnalysisQuery, Result<IncomeAnalysisDto>>
{
    private readonly IUnitOfWork _unitOfWork;

    public GetIncomeAnalysisQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<GetIncomeAnalysisQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<IncomeAnalysisDto>> Handle(
        GetIncomeAnalysisQuery request,
        CancellationToken cancellationToken)
    {
        GetCurrentUserId("get income analysis");

        var statement = await _unitOfWork.FinancialStatements.GetByTransactionLogIdAsync(
            request.TransactionLogId, cancellationToken);

        if (statement is null)
            return Result<IncomeAnalysisDto>.Failure(
                "Financial statement not found for the specified transaction log.");

        var dto = new IncomeAnalysisDto
        {
            TotalIncome = statement.TotalIncome,
            AverageMonthlyIncome = statement.AverageMonthlyIncome,
            IncomeStabilityScore = statement.IncomeStabilityScore,
            IncomeBreakdown = statement.IncomeBreakdown,
            MonthlyIncomeTrend = statement.MonthlyTrends
        };

        return Result<IncomeAnalysisDto>.Success(dto);
    }
}
