using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Analytics.Queries;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Analytics;

namespace VelocityCredit.Application.Analytics.Handlers;

/// <summary>Returns savings analysis derived from a transaction log's financial statement.</summary>
public class GetSavingsAnalysisQueryHandler
    : BaseCommandHandler, IRequestHandler<GetSavingsAnalysisQuery, Result<SavingsAnalysisDto>>
{
    private readonly IUnitOfWork _unitOfWork;

    public GetSavingsAnalysisQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<GetSavingsAnalysisQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<SavingsAnalysisDto>> Handle(
        GetSavingsAnalysisQuery request,
        CancellationToken cancellationToken)
    {
        GetCurrentUserId("get savings analysis");

        var statement = await _unitOfWork.FinancialStatements.GetByTransactionLogIdAsync(
            request.TransactionLogId, cancellationToken);

        if (statement is null)
            return Result<SavingsAnalysisDto>.Failure(
                "Financial statement not found for the specified transaction log.");

        var dto = new SavingsAnalysisDto
        {
            TotalIncome = statement.TotalIncome,
            TotalExpenses = statement.TotalExpenses,
            NetSavings = statement.NetSavings,
            SavingsRate = statement.SavingsRate,
            MonthlySavingsTrend = statement.MonthlyTrends,
            SavingsRateCategory = CategorizeSavingsRate(statement.SavingsRate)
        };

        return Result<SavingsAnalysisDto>.Success(dto);
    }

    private static string CategorizeSavingsRate(decimal rate) => rate switch
    {
        >= 30m => "Excellent",
        >= 20m => "Good",
        >= 10m => "Fair",
        >= 0m => "Low",
        _ => "Negative"
    };
}
