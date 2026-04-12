using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.ApiClient.Services;

/// <summary>
/// API client interface for active loan management operations.
/// </summary>
public interface ILoansApiClient
{
    /// <summary>
    /// Gets a paginated list of the authenticated borrower's loans.
    /// </summary>
    Task<ApiResponse<PagedResult<LoanSummaryDto>>> GetMyLoansAsync(
        int pageNumber = 1,
        int pageSize = 10,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the full detail of a single loan including EMI schedule.
    /// </summary>
    Task<ApiResponse<LoanDetailDto>> GetLoanAsync(
        Guid loanId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the repayment schedule (EMI list) for a loan.
    /// </summary>
    Task<ApiResponse<List<EmiDto>>> GetRepaymentScheduleAsync(
        Guid loanId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the borrower's dashboard summary (active loans, next EMI, overdue info).
    /// </summary>
    Task<ApiResponse<DashboardSummaryDto>> GetDashboardAsync(
        CancellationToken cancellationToken = default);
}
