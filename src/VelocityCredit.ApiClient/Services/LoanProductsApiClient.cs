using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;
using Microsoft.Extensions.Logging;

namespace VelocityCredit.ApiClient.Services;

/// <summary>
/// API client for loan product catalogue and calculator operations.
/// </summary>
public sealed class LoanProductsApiClient : ApiClientServiceBase, ILoanProductsApiClient
{
    /// <summary>
    /// Initializes a new instance of the <see cref="LoanProductsApiClient"/> class.
    /// </summary>
    public LoanProductsApiClient(HttpClient httpClient, ILogger<LoanProductsApiClient> logger)
        : base(httpClient, logger)
    {
    }

    /// <inheritdoc/>
    protected override string BasePath => "api/v1/loan-products";

    /// <inheritdoc/>
    public Task<ApiResponse<PagedResult<LoanProductDto>>> GetProductsAsync(
        int pageNumber = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
        => GetAsync<PagedResult<LoanProductDto>>(
            $"?pageNumber={pageNumber}&pageSize={pageSize}",
            cancellationToken);

    /// <inheritdoc/>
    public Task<ApiResponse<LoanProductDto>> GetProductByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
        => GetAsync<LoanProductDto>($"{id}", cancellationToken);

    /// <inheritdoc/>
    public Task<ApiResponse<EmiCalculationDto>> CalculateEmiAsync(
        decimal principalAmount,
        decimal interestRatePerAnnum,
        int tenureMonths,
        CancellationToken cancellationToken = default)
        => GetAsync<EmiCalculationDto>(
            $"calculator?principalAmount={principalAmount}&interestRatePerAnnum={interestRatePerAnnum}&tenureMonths={tenureMonths}",
            cancellationToken);

    /// <inheritdoc/>
    public Task<ApiResponse<EligibilityResultDto>> CheckEligibilityAsync(
        Guid productId,
        decimal requestedAmount,
        int tenureMonths,
        CancellationToken cancellationToken = default)
        => GetAsync<EligibilityResultDto>(
            $"{productId}/eligibility?requestedAmount={requestedAmount}&tenureMonths={tenureMonths}",
            cancellationToken);
}
