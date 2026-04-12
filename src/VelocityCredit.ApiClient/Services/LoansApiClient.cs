using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;
using Microsoft.Extensions.Logging;

namespace VelocityCredit.ApiClient.Services;

/// <summary>
/// API client for active loan management operations.
/// </summary>
public sealed class LoansApiClient : ApiClientServiceBase, ILoansApiClient
{
    /// <summary>
    /// Initializes a new instance of the <see cref="LoansApiClient"/> class.
    /// </summary>
    public LoansApiClient(HttpClient httpClient, ILogger<LoansApiClient> logger)
        : base(httpClient, logger)
    {
    }

    /// <inheritdoc/>
    protected override string BasePath => "api/v1/loans";

    /// <inheritdoc/>
    public Task<ApiResponse<PagedResult<LoanSummaryDto>>> GetMyLoansAsync(
        int pageNumber = 1,
        int pageSize = 10,
        CancellationToken cancellationToken = default)
        => GetAsync<PagedResult<LoanSummaryDto>>(
            $"?pageNumber={pageNumber}&pageSize={pageSize}",
            cancellationToken);

    /// <inheritdoc/>
    public Task<ApiResponse<LoanDetailDto>> GetLoanAsync(
        Guid loanId,
        CancellationToken cancellationToken = default)
        => GetAsync<LoanDetailDto>($"{loanId}", cancellationToken);

    /// <inheritdoc/>
    public Task<ApiResponse<List<EmiDto>>> GetRepaymentScheduleAsync(
        Guid loanId,
        CancellationToken cancellationToken = default)
        => GetAsync<List<EmiDto>>($"{loanId}/schedule", cancellationToken);

    /// <inheritdoc/>
    public Task<ApiResponse<DashboardSummaryDto>> GetDashboardAsync(
        CancellationToken cancellationToken = default)
        => GetAsync<DashboardSummaryDto>("dashboard", cancellationToken);
}
