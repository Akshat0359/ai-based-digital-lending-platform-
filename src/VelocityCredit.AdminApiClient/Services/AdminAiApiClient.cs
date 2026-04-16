using VelocityCredit.Contracts.AI;
using VelocityCredit.Contracts.Common;
using Microsoft.Extensions.Logging;

namespace VelocityCredit.AdminApiClient.Services;

/// <summary>
/// API client for admin AI operations including credit scoring,
/// anomaly detection, and AI dashboard.
/// </summary>
public sealed class AdminAiApiClient : AdminApiClientServiceBase, IAdminAiApiClient
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AdminAiApiClient"/> class.
    /// </summary>
    /// <param name="httpClient">The HTTP client instance.</param>
    /// <param name="logger">The logger instance.</param>
    public AdminAiApiClient(HttpClient httpClient, ILogger<AdminAiApiClient> logger)
        : base(httpClient, logger)
    {
    }

    /// <inheritdoc />
    protected override string BasePath => "api/v1/admin/ai";

    /// <inheritdoc />
    public Task<ApiResponse<AiDashboardResponseDto>> GetDashboardAsync(
        CancellationToken cancellationToken = default)
        => GetAsync<AiDashboardResponseDto>("dashboard", cancellationToken);

    /// <inheritdoc />
    public Task<ApiResponse<PagedResult<CreditAssessmentDto>>> GetAllCreditScoresAsync(
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
        => GetAsync<PagedResult<CreditAssessmentDto>>(
            $"credit-scores?page={page}&pageSize={pageSize}",
            cancellationToken);

    /// <inheritdoc />
    public Task<ApiResponse<CreditAssessmentDto>> GetCreditScoreAsync(
        Guid id,
        CancellationToken cancellationToken = default)
        => GetAsync<CreditAssessmentDto>(
            $"credit-scores/{id}",
            cancellationToken);

    /// <inheritdoc />
    public Task<ApiResponse<bool>> OverrideCreditScoreAsync(
        Guid id,
        OverrideCreditAssessmentRequest request,
        CancellationToken cancellationToken = default)
        => PutAsync<OverrideCreditAssessmentRequest, bool>(
            $"credit-scores/{id}/override",
            request,
            cancellationToken);

    /// <inheritdoc />
    public Task<ApiResponse<AnomalyDetectionResponseDto>> RunAnomalyDetectionAsync(
        TriggerAnomalyDetectionRequest request,
        CancellationToken cancellationToken = default)
        => PostAsync<TriggerAnomalyDetectionRequest, AnomalyDetectionResponseDto>(
            "anomalies/run",
            request,
            cancellationToken);
}
