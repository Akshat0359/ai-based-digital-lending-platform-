using VelocityCredit.Contracts.Analytics;
using VelocityCredit.Contracts.Common;

namespace VelocityCredit.ApiClient.Services;

/// <summary>
/// API client interface for bank statement analytics operations including
/// upload, transaction browsing, and financial analysis retrieval.
/// </summary>
public interface IAnalyticsApiClient
{
    /// <summary>
    /// Uploads a bank statement file for parsing and analysis.
    /// </summary>
    Task<ApiResponse<TransactionLogSummaryDto>> UploadStatementAsync(
        Stream fileStream,
        string fileName,
        string? bankName,
        CancellationToken ct = default);

    /// <summary>
    /// Gets a paginated list of the current user's uploaded transaction logs.
    /// </summary>
    Task<ApiResponse<PagedResult<TransactionLogSummaryDto>>> GetTransactionLogsAsync(
        int pageNumber = 1,
        int pageSize = 20,
        CancellationToken ct = default);

    /// <summary>
    /// Gets parsed transactions for a given transaction log, with optional filters.
    /// </summary>
    Task<ApiResponse<PagedResult<TransactionRecordDto>>> GetTransactionsAsync(
        Guid logId,
        string? category = null,
        string? type = null,
        int pageNumber = 1,
        int pageSize = 50,
        CancellationToken ct = default);

    /// <summary>
    /// Gets the full financial statement generated from a transaction log.
    /// </summary>
    Task<ApiResponse<FinancialStatementDto>> GetFinancialStatementAsync(
        Guid logId,
        CancellationToken ct = default);

    /// <summary>
    /// Gets income analysis derived from a transaction log's financial statement.
    /// </summary>
    Task<ApiResponse<IncomeAnalysisDto>> GetIncomeAnalysisAsync(
        Guid logId,
        CancellationToken ct = default);

    /// <summary>
    /// Gets expense analysis derived from a transaction log's financial statement.
    /// </summary>
    Task<ApiResponse<ExpenseAnalysisDto>> GetExpenseAnalysisAsync(
        Guid logId,
        CancellationToken ct = default);

    /// <summary>
    /// Gets savings analysis derived from a transaction log's financial statement.
    /// </summary>
    Task<ApiResponse<SavingsAnalysisDto>> GetSavingsAnalysisAsync(
        Guid logId,
        CancellationToken ct = default);

    /// <summary>
    /// Overrides the auto-categorised category of a transaction record.
    /// </summary>
    Task<ApiResponse<TransactionRecordDto>> OverrideCategoryAsync(
        Guid transactionId,
        string category,
        string? subCategory,
        CancellationToken ct = default);
}
