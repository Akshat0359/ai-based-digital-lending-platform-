using VelocityCredit.Contracts.Analytics;
using VelocityCredit.Contracts.Common;
using Microsoft.Extensions.Logging;

namespace VelocityCredit.AdminApiClient.Services;

/// <summary>
/// API client for admin analytics operations including
/// borrower financial statements and statement retrieval.
/// </summary>
public sealed class AdminAnalyticsApiClient : AdminApiClientServiceBase, IAdminAnalyticsApiClient
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AdminAnalyticsApiClient"/> class.
    /// </summary>
    /// <param name="httpClient">The HTTP client instance.</param>
    /// <param name="logger">The logger instance.</param>
    public AdminAnalyticsApiClient(HttpClient httpClient, ILogger<AdminAnalyticsApiClient> logger)
        : base(httpClient, logger)
    {
    }

    /// <inheritdoc />
    protected override string BasePath => "api/v1/admin";

    /// <inheritdoc />
    public Task<ApiResponse<PagedResult<TransactionLogSummaryDto>>> GetBorrowerFinancialStatementsAsync(
        Guid borrowerId,
        int pageNumber = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
        => GetAsync<PagedResult<TransactionLogSummaryDto>>(
            $"borrowers/{borrowerId}/financial-statements?pageNumber={pageNumber}&pageSize={pageSize}",
            cancellationToken);

    /// <inheritdoc />
    public Task<ApiResponse<FinancialStatementDto>> GetFinancialStatementAsync(
        Guid logId,
        CancellationToken cancellationToken = default)
        => GetAsync<FinancialStatementDto>(
            $"analytics/logs/{logId}/statement",
            cancellationToken);
}
