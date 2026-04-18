using VelocityCredit.Contracts.AI;
using VelocityCredit.Contracts.Common;
using Microsoft.Extensions.Logging;

namespace VelocityCredit.ApiClient.Services;

/// <summary>
/// API client for AI credit scoring, recommendations, anomaly detection,
/// and financial health endpoints.
/// </summary>
public sealed class AiApiClient : ApiClientServiceBase, IAiApiClient
{
    public AiApiClient(HttpClient httpClient, ILogger<AiApiClient> logger)
        : base(httpClient, logger)
    {
    }

    /// <inheritdoc/>
    protected override string BasePath => "api/v1/ai";

    /// <inheritdoc/>
    public Task<ApiResponse<CreditScoreResponseDto>> GetCreditScoreAsync(
        GetCreditScoreRequest request,
        CancellationToken cancellationToken = default)
        => PostAsync<GetCreditScoreRequest, CreditScoreResponseDto>(
            "credit-score", request, cancellationToken);

    /// <inheritdoc/>
    public Task<ApiResponse<CreditAssessmentDto>> GetCreditAssessmentByBorrowerAsync(
        Guid borrowerId,
        CancellationToken cancellationToken = default)
        => GetAsync<CreditAssessmentDto>(
            $"credit-score/{borrowerId}", cancellationToken);

    /// <inheritdoc/>
    public Task<ApiResponse<CreditAssessmentDto>> GetCreditAssessmentByApplicationAsync(
        Guid applicationId,
        CancellationToken cancellationToken = default)
        => GetAsync<CreditAssessmentDto>(
            $"credit-score/application/{applicationId}", cancellationToken);

    /// <inheritdoc/>
    public Task<ApiResponse<LoanRecommendationResponseDto>> GetRecommendationsAsync(
        Guid borrowerId,
        CancellationToken cancellationToken = default)
        => GetAsync<LoanRecommendationResponseDto>(
            $"recommendations/{borrowerId}", cancellationToken);

    /// <inheritdoc/>
    public Task<ApiResponse<List<AnomalyAlertDto>>> GetAnomalyAlertsAsync(
        Guid borrowerId,
        string? status = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var endpoint = $"anomalies/{borrowerId}?page={page}&pageSize={pageSize}";
        if (!string.IsNullOrWhiteSpace(status))
            endpoint += $"&status={Uri.EscapeDataString(status)}";

        return GetAsync<List<AnomalyAlertDto>>(endpoint, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<ApiResponse<bool>> DismissAnomalyAlertAsync(
        Guid alertId,
        DismissAnomalyAlertRequest request,
        CancellationToken cancellationToken = default)
        => PostAsync<DismissAnomalyAlertRequest, bool>(
            $"anomalies/{alertId}/dismiss", request, cancellationToken);

    /// <inheritdoc/>
    public Task<ApiResponse<FinancialHealthResponseDto>> GetFinancialHealthAsync(
        Guid borrowerId,
        CancellationToken cancellationToken = default)
        => GetAsync<FinancialHealthResponseDto>(
            $"financial-health/{borrowerId}", cancellationToken);

    /// <inheritdoc/>
    public Task<ApiResponse<AiStatusDto>> GetStatusAsync(
        CancellationToken cancellationToken = default)
        => GetAsync<AiStatusDto>("status", cancellationToken);
}
