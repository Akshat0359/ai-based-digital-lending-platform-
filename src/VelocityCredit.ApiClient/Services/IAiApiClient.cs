using VelocityCredit.Contracts.AI;
using VelocityCredit.Contracts.Common;

namespace VelocityCredit.ApiClient.Services;

/// <summary>
/// API client interface for AI credit scoring, recommendations, anomaly detection,
/// and financial health endpoints.
/// </summary>
public interface IAiApiClient
{
    /// <summary>Requests an AI credit score for the given borrower and loan parameters.</summary>
    Task<ApiResponse<CreditScoreResponseDto>> GetCreditScoreAsync(
        GetCreditScoreRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Gets the latest credit assessment for a borrower.</summary>
    Task<ApiResponse<CreditAssessmentDto>> GetCreditAssessmentByBorrowerAsync(
        Guid borrowerId,
        CancellationToken cancellationToken = default);

    /// <summary>Gets the credit assessment linked to a specific loan application.</summary>
    Task<ApiResponse<CreditAssessmentDto>> GetCreditAssessmentByApplicationAsync(
        Guid applicationId,
        CancellationToken cancellationToken = default);

    /// <summary>Gets AI loan product recommendations for a borrower.</summary>
    Task<ApiResponse<LoanRecommendationResponseDto>> GetRecommendationsAsync(
        Guid borrowerId,
        CancellationToken cancellationToken = default);

    /// <summary>Gets anomaly alerts for a borrower.</summary>
    Task<ApiResponse<List<AnomalyAlertDto>>> GetAnomalyAlertsAsync(
        Guid borrowerId,
        string? status = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default);

    /// <summary>Dismisses an anomaly alert with a reason.</summary>
    Task<ApiResponse<bool>> DismissAnomalyAlertAsync(
        Guid alertId,
        DismissAnomalyAlertRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Gets financial health assessment for a borrower.</summary>
    Task<ApiResponse<FinancialHealthResponseDto>> GetFinancialHealthAsync(
        Guid borrowerId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the non-sensitive AI configuration snapshot used by the Blazor UI
    /// to render friendly degradation banners when the chatbot is in FAQ
    /// fallback mode or ONNX models are unavailable.
    /// </summary>
    Task<ApiResponse<AiStatusDto>> GetStatusAsync(
        CancellationToken cancellationToken = default);
}
