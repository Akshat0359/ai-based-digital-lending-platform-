using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.Common;
using Microsoft.Extensions.Logging;

namespace VelocityCredit.ApiClient.Services;

/// <summary>
/// API client for admin application review and management operations.
/// </summary>
public sealed class AdminApplicationsApiClient : ApiClientServiceBase, IAdminApplicationsApiClient
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AdminApplicationsApiClient"/> class.
    /// </summary>
    public AdminApplicationsApiClient(HttpClient httpClient, ILogger<AdminApplicationsApiClient> logger)
        : base(httpClient, logger)
    {
    }

    /// <inheritdoc/>
    protected override string BasePath => "api/v1/admin/applications";

    /// <inheritdoc/>
    public Task<ApiResponse<ApplicationReviewDto>> GetApplicationFullReviewAsync(
        Guid applicationId,
        CancellationToken cancellationToken = default)
        => GetAsync<ApplicationReviewDto>($"{applicationId}/review", cancellationToken);

    /// <inheritdoc/>
    public Task<ApiResponse<BatchReviewResultDto>> BatchReviewAsync(
        BatchReviewRequest request,
        CancellationToken cancellationToken = default)
        => PostAsync<BatchReviewRequest, BatchReviewResultDto>(
            "batch-review", request, cancellationToken);

    /// <inheritdoc/>
    public Task<ApiResponse<ApplicationAssignmentDto>> AssignApplicationAsync(
        Guid applicationId,
        AssignApplicationRequest request,
        CancellationToken cancellationToken = default)
        => PostAsync<AssignApplicationRequest, ApplicationAssignmentDto>(
            $"{applicationId}/assign", request, cancellationToken);

    /// <inheritdoc/>
    public Task<ApiResponse<RequestInfoResultDto>> RequestInfoAsync(
        Guid applicationId,
        RequestInfoRequest request,
        CancellationToken cancellationToken = default)
        => PostAsync<RequestInfoRequest, RequestInfoResultDto>(
            $"{applicationId}/request-info", request, cancellationToken);
}
