using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.ApiClient.Services;

/// <summary>
/// API client interface for loan product catalogue and calculator operations.
/// </summary>
public interface ILoanProductsApiClient
{
    /// <summary>
    /// Gets a paginated list of active loan products. Anonymous access allowed.
    /// </summary>
    Task<ApiResponse<PagedResult<LoanProductDto>>> GetProductsAsync(
        int pageNumber = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a single loan product by ID. Anonymous access allowed.
    /// </summary>
    Task<ApiResponse<LoanProductDto>> GetProductByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Calculates EMI for given principal, rate and tenure. Anonymous access allowed.
    /// </summary>
    Task<ApiResponse<EmiCalculationDto>> CalculateEmiAsync(
        decimal principalAmount,
        decimal interestRatePerAnnum,
        int tenureMonths,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Checks whether the authenticated borrower is eligible for a given product.
    /// </summary>
    Task<ApiResponse<EligibilityResultDto>> CheckEligibilityAsync(
        Guid productId,
        decimal requestedAmount,
        int tenureMonths,
        CancellationToken cancellationToken = default);
}
