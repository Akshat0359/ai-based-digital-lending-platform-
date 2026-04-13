using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Analytics.Queries;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Analytics;

namespace VelocityCredit.Application.Analytics.Handlers;

/// <summary>Returns expense analysis derived from a transaction log's financial statement.</summary>
public class GetExpenseAnalysisQueryHandler
    : BaseCommandHandler, IRequestHandler<GetExpenseAnalysisQuery, Result<ExpenseAnalysisDto>>
{
    private readonly IUnitOfWork _unitOfWork;

    public GetExpenseAnalysisQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<GetExpenseAnalysisQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<ExpenseAnalysisDto>> Handle(
        GetExpenseAnalysisQuery request,
        CancellationToken cancellationToken)
    {
        GetCurrentUserId("get expense analysis");

        var statement = await _unitOfWork.FinancialStatements.GetByTransactionLogIdAsync(
            request.TransactionLogId, cancellationToken);

        if (statement is null)
            return Result<ExpenseAnalysisDto>.Failure(
                "Financial statement not found for the specified transaction log.");

        var dto = new ExpenseAnalysisDto
        {
            TotalExpenses = statement.TotalExpenses,
            AverageMonthlyExpenses = statement.AverageMonthlyExpenses,
            RecurringExpenseTotal = statement.RecurringExpenseTotal,
            TopExpenseCategories = statement.TopExpenseCategories,
            ExpenseBreakdown = statement.ExpenseBreakdown,
            MonthlyExpenseTrend = statement.MonthlyTrends
        };

        return Result<ExpenseAnalysisDto>.Success(dto);
    }
}
