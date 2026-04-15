using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace VelocityCredit.ApiClient.Services;

/// <summary>
/// API client for loan application lifecycle operations.
/// </summary>
public sealed class LoanApplicationsApiClient : ApiClientServiceBase, ILoanApplicationsApiClient
{
    /// <summary>
    /// Initializes a new instance of the <see cref="LoanApplicationsApiClient"/> class.
    /// </summary>
    public LoanApplicationsApiClient(HttpClient httpClient, ILogger<LoanApplicationsApiClient> logger)
        : base(httpClient, logger)
    {
    }

    /// <inheritdoc/>
    protected override string BasePath => "api/v1/loan-applications";

    /// <inheritdoc/>
    public Task<ApiResponse<PagedResult<LoanApplicationSummaryDto>>> GetApplicationsAsync(
        ApplicationStatus? status = null,
        DateTime? dateFrom = null,
        DateTime? dateTo = null,
        decimal? minAmount = null,
        decimal? maxAmount = null,
        string? sortBy = null,
        bool ascending = true,
        int pageNumber = 1,
        int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var queryParams = new List<string>
        {
            $"pageNumber={pageNumber}",
            $"pageSize={pageSize}",
            $"ascending={ascending}"
        };

        if (status.HasValue)
            queryParams.Add($"status={status.Value}");
        if (dateFrom.HasValue)
            queryParams.Add($"dateFrom={dateFrom.Value:O}");
        if (dateTo.HasValue)
            queryParams.Add($"dateTo={dateTo.Value:O}");
        if (minAmount.HasValue)
            queryParams.Add($"minAmount={minAmount.Value}");
        if (maxAmount.HasValue)
            queryParams.Add($"maxAmount={maxAmount.Value}");
        if (!string.IsNullOrWhiteSpace(sortBy))
            queryParams.Add($"sortBy={Uri.EscapeDataString(sortBy)}");

        var query = string.Join("&", queryParams);
        return GetAsync<PagedResult<LoanApplicationSummaryDto>>($"?{query}", cancellationToken);
    }

    /// <inheritdoc/>
    public Task<ApiResponse<PagedResult<LoanApplicationSummaryDto>>> GetMyApplicationsAsync(
        int pageNumber = 1,
        int pageSize = 10,
        CancellationToken cancellationToken = default)
        => GetAsync<PagedResult<LoanApplicationSummaryDto>>(
            $"?pageNumber={pageNumber}&pageSize={pageSize}",
            cancellationToken);

    /// <inheritdoc/>
    public Task<ApiResponse<LoanApplicationDetailDto>> GetApplicationAsync(
        Guid applicationId,
        CancellationToken cancellationToken = default)
        => GetAsync<LoanApplicationDetailDto>($"{applicationId}", cancellationToken);

    /// <inheritdoc/>
    public Task<ApiResponse<LoanApplicationDetailDto>> CreateApplicationAsync(
        CreateLoanApplicationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        return PostAsync<CreateLoanApplicationRequest, LoanApplicationDetailDto>(
            string.Empty, request, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<ApiResponse<LoanApplicationDetailDto>> SaveStepAsync(
        Guid applicationId,
        UpdateApplicationStepRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        return PutAsync<UpdateApplicationStepRequest, LoanApplicationDetailDto>(
            $"{applicationId}/step", request, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<ApiResponse<LoanApplicationDetailDto>> SubmitApplicationAsync(
        Guid applicationId,
        CancellationToken cancellationToken = default)
        => PostAsync<object, LoanApplicationDetailDto>(
            $"{applicationId}/submit", new { }, cancellationToken);

    /// <inheritdoc/>
    public Task<ApiResponse<LoanApplicationDetailDto>> CancelApplicationAsync(
        Guid applicationId,
        CancelApplicationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        return PostAsync<CancelApplicationRequest, LoanApplicationDetailDto>(
            $"{applicationId}/cancel", request, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<ApiResponse<GuarantorDto>> AddGuarantorAsync(
        Guid applicationId,
        AddGuarantorRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        return PostAsync<AddGuarantorRequest, GuarantorDto>(
            $"{applicationId}/guarantors", request, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<ApiResponse<bool>> RemoveGuarantorAsync(
        Guid applicationId,
        Guid guarantorId,
        CancellationToken cancellationToken = default)
        => DeleteAsync($"{applicationId}/guarantors/{guarantorId}", cancellationToken);

    /// <inheritdoc/>
    public Task<ApiResponse<LoanApplicationDetailDto>> ReviewApplicationAsync(
        Guid applicationId,
        ReviewApplicationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        return PostAsync<ReviewApplicationRequest, LoanApplicationDetailDto>(
            $"{applicationId}/review", request, cancellationToken);
    }
}
