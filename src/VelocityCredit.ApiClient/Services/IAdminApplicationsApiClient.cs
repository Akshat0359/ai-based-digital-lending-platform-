using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.Common;

namespace VelocityCredit.ApiClient.Services;

/// <summary>
/// API client interface for admin application review and management operations.
/// </summary>
public interface IAdminApplicationsApiClient
{
    /// <summary>
    /// Gets the full review details for a loan application, including applicant info,
    /// financial data, AI assessment, documents, and status history.
    /// </summary>
    /// <param name="applicationId">Identifier of the application to review.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<ApiResponse<ApplicationReviewDto>> GetApplicationFullReviewAsync(
        Guid applicationId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Performs a batch review operation on multiple applications with the same decision.
    /// </summary>
    /// <param name="request">Batch review request containing application IDs and decision.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<ApiResponse<BatchReviewResultDto>> BatchReviewAsync(
        BatchReviewRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Assigns a loan application to an admin reviewer.
    /// </summary>
    /// <param name="applicationId">Identifier of the application to assign.</param>
    /// <param name="request">Assignment request containing the target admin user.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<ApiResponse<ApplicationAssignmentDto>> AssignApplicationAsync(
        Guid applicationId,
        AssignApplicationRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Requests additional information or documents from the applicant.
    /// </summary>
    /// <param name="applicationId">Identifier of the application.</param>
    /// <param name="request">Request details including document types and message.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<ApiResponse<RequestInfoResultDto>> RequestInfoAsync(
        Guid applicationId,
        RequestInfoRequest request,
        CancellationToken cancellationToken = default);
}
