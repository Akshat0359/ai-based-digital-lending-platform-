using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Analytics;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Analytics.Queries;

/// <summary>Returns a paged list of the current user's transaction logs.</summary>
public record GetTransactionLogsQuery(
    int PageNumber,
    int PageSize
) : IRequest<Result<PagedTransactionLogResult>>;

/// <summary>Paged result set for transaction logs.</summary>
public record PagedTransactionLogResult(
    IReadOnlyList<TransactionLogSummaryDto> Items,
    int TotalCount,
    int PageNumber,
    int PageSize);

/// <summary>Returns paged transaction records for a log, with optional filtering.</summary>
public record GetTransactionRecordsQuery(
    Guid TransactionLogId,
    string? Category,
    DateOnly? DateFrom,
    DateOnly? DateTo,
    TransactionType? Type,
    int PageNumber,
    int PageSize
) : IRequest<Result<PagedTransactionRecordResult>>;

/// <summary>Paged result set for transaction records.</summary>
public record PagedTransactionRecordResult(
    IReadOnlyList<TransactionRecordDto> Items,
    int TotalCount,
    int PageNumber,
    int PageSize);

/// <summary>Returns the full financial statement for a transaction log.</summary>
public record GetFinancialStatementQuery(Guid TransactionLogId) : IRequest<Result<FinancialStatementDto>>;

/// <summary>Returns income analysis derived from a transaction log's financial statement.</summary>
public record GetIncomeAnalysisQuery(Guid TransactionLogId) : IRequest<Result<IncomeAnalysisDto>>;

/// <summary>Returns expense analysis derived from a transaction log's financial statement.</summary>
public record GetExpenseAnalysisQuery(Guid TransactionLogId) : IRequest<Result<ExpenseAnalysisDto>>;

/// <summary>Returns savings analysis derived from a transaction log's financial statement.</summary>
public record GetSavingsAnalysisQuery(Guid TransactionLogId) : IRequest<Result<SavingsAnalysisDto>>;

/// <summary>Admin query: returns a paged list of transaction logs for a specific borrower.</summary>
public record GetBorrowerTransactionLogsQuery(
    Guid BorrowerId,
    int PageNumber,
    int PageSize
) : IRequest<Result<PagedTransactionLogResult>>;
