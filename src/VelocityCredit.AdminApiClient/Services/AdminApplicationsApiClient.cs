using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;
using Microsoft.Extensions.Logging;

namespace VelocityCredit.AdminApiClient.Services;

/// <summary>
/// API client for admin loan application management operations.
/// </summary>
public sealed class AdminApplicationsApiClient : AdminApiClientServiceBase, IAdminApplicationsApiClient
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AdminApplicationsApiClient"/> class.
    /// </summary>
    /// <param name="httpClient">The HTTP client instance.</param>
    /// <param name="logger">The logger instance.</param>
    public AdminApplicationsApiClient(HttpClient httpClient, ILogger<AdminApplicationsApiClient> logger)
        : base(httpClient, logger)
    {
    }

    /// <inheritdoc />
    protected override string BasePath => "api/v1/admin/applications";

    /// <inheritdoc />
    public Task<ApiResponse<PagedResult<LoanApplicationSummaryDto>>> GetQueueAsync(
        string? status = null,
        DateOnly? dateFrom = null,
        DateOnly? dateTo = null,
        decimal? minAmount = null,
        decimal? maxAmount = null,
        string? sortBy = null,
        bool ascending = true,
        int pageNumber = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var endpoint = $"?pageNumber={pageNumber}&pageSize={pageSize}&ascending={ascending}";

        if (!string.IsNullOrWhiteSpace(status))
            endpoint += $"&status={Uri.EscapeDataString(status)}";

        if (dateFrom.HasValue)
            endpoint += $"&dateFrom={dateFrom.Value:yyyy-MM-dd}";

        if (dateTo.HasValue)
            endpoint += $"&dateTo={dateTo.Value:yyyy-MM-dd}";

        if (minAmount.HasValue)
            endpoint += $"&minAmount={minAmount.Value}";

        if (maxAmount.HasValue)
            endpoint += $"&maxAmount={maxAmount.Value}";

        if (!string.IsNullOrWhiteSpace(sortBy))
            endpoint += $"&sortBy={Uri.EscapeDataString(sortBy)}";

        return GetAsync<PagedResult<LoanApplicationSummaryDto>>(endpoint, cancellationToken);
    }

    /// <inheritdoc />
    public Task<ApiResponse<AdminApplicationDetailDto>> GetDetailAsync(
        Guid id,
        CancellationToken cancellationToken = default)
        => GetAsync<AdminApplicationDetailDto>(
            $"{id}",
            cancellationToken);

    /// <inheritdoc />
    public Task<ApiResponse<LoanApplicationDetailDto>> PickUpAsync(
        Guid id,
        CancellationToken cancellationToken = default)
        => PostAsync<object, LoanApplicationDetailDto>(
            $"{id}/pick-up",
            new { },
            cancellationToken);

    /// <inheritdoc />
    public Task<ApiResponse<LoanApplicationDetailDto>> ReviewAsync(
        Guid id,
        ReviewApplicationRequest request,
        CancellationToken cancellationToken = default)
        => PostAsync<ReviewApplicationRequest, LoanApplicationDetailDto>(
            $"{id}/review",
            request,
            cancellationToken);

    /// <inheritdoc />
    public Task<ApiResponse<ApplicationReviewDto>> GetApplicationFullReviewAsync(
        Guid applicationId,
        CancellationToken cancellationToken = default)
        => GetAsync<ApplicationReviewDto>(
            $"{applicationId}/full",
            cancellationToken);

    /// <inheritdoc />
    public Task<ApiResponse<BatchReviewResultDto>> BatchReviewAsync(
        BatchReviewRequest request,
        CancellationToken cancellationToken = default)
        => PostAsync<BatchReviewRequest, BatchReviewResultDto>(
            "batch-review",
            request,
            cancellationToken);

    /// <inheritdoc />
    public Task<ApiResponse<ApplicationAssignmentDto>> AssignApplicationAsync(
        Guid applicationId,
        AssignApplicationRequest request,
        CancellationToken cancellationToken = default)
        => PostAsync<AssignApplicationRequest, ApplicationAssignmentDto>(
            $"{applicationId}/assign",
            request,
            cancellationToken);

    /// <inheritdoc />
    public Task<ApiResponse<RequestInfoResultDto>> RequestInfoAsync(
        Guid applicationId,
        RequestInfoRequest request,
        CancellationToken cancellationToken = default)
        => PostAsync<RequestInfoRequest, RequestInfoResultDto>(
            $"{applicationId}/request-info",
            request,
            cancellationToken);

    /// <inheritdoc />
    public async Task<DocumentDownload> DownloadDocumentAsync(
        Guid applicationId,
        Guid documentId,
        CancellationToken cancellationToken = default)
    {
        var (bytes, contentType, fileName) = await GetRawAsync(
            $"{applicationId}/documents/{documentId}/download", cancellationToken);
        return new DocumentDownload(bytes, contentType, fileName);
    }
}
