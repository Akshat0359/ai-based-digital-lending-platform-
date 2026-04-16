using VelocityCredit.Contracts.Analytics;
using VelocityCredit.Contracts.Common;

namespace VelocityCredit.AdminApiClient.Services;

/// <summary>
/// API client interface for admin analytics operations including
/// borrower financial statements and statement retrieval.
/// </summary>
public interface IAdminAnalyticsApiClient
{
    /// <summary>
    /// Gets a paginated list of financial statements for a specific borrower.
    /// </summary>
    /// <param name="borrowerId">The unique identifier of the borrower.</param>
    /// <param name="pageNumber">The page number to retrieve.</param>
    /// <param name="pageSize">The number of items per page.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<ApiResponse<PagedResult<TransactionLogSummaryDto>>> GetBorrowerFinancialStatementsAsync(
        Guid borrowerId,
        int pageNumber = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the full financial statement generated from a transaction log.
    /// </summary>
    /// <param name="logId">The unique identifier of the transaction log.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<ApiResponse<FinancialStatementDto>> GetFinancialStatementAsync(
        Guid logId,
        CancellationToken cancellationToken = default);
}
