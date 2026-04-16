using VelocityCredit.Contracts.AI;
using VelocityCredit.Contracts.Common;

namespace VelocityCredit.AdminApiClient.Services;

/// <summary>
/// API client interface for admin AI operations including credit scoring,
/// anomaly detection, and AI dashboard.
/// </summary>
public interface IAdminAiApiClient
{
    /// <summary>
    /// Gets the AI dashboard summary including model health and recent activity.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<ApiResponse<AiDashboardResponseDto>> GetDashboardAsync(
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a paginated list of all credit score assessments.
    /// </summary>
    /// <param name="page">Page number (1-based).</param>
    /// <param name="pageSize">Number of items per page.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<ApiResponse<PagedResult<CreditAssessmentDto>>> GetAllCreditScoresAsync(
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a specific credit score assessment by its identifier.
    /// </summary>
    /// <param name="id">The unique identifier of the credit assessment.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<ApiResponse<CreditAssessmentDto>> GetCreditScoreAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Overrides a credit score assessment with admin-specified values.
    /// </summary>
    /// <param name="id">The unique identifier of the credit assessment to override.</param>
    /// <param name="request">The override request details.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<ApiResponse<bool>> OverrideCreditScoreAsync(
        Guid id,
        OverrideCreditAssessmentRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Triggers an anomaly detection run with the specified parameters.
    /// </summary>
    /// <param name="request">The anomaly detection request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<ApiResponse<AnomalyDetectionResponseDto>> RunAnomalyDetectionAsync(
        TriggerAnomalyDetectionRequest request,
        CancellationToken cancellationToken = default);
}
