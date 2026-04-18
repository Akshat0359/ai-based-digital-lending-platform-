using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.AdminApiClient.Services;

/// <summary>
/// API client interface for admin loan application management operations.
/// </summary>
public interface IAdminApplicationsApiClient
{
    /// <summary>
    /// Gets a paginated queue of loan applications with optional filtering and sorting.
    /// </summary>
    /// <param name="status">Optional status filter.</param>
    /// <param name="dateFrom">Optional start date filter.</param>
    /// <param name="dateTo">Optional end date filter.</param>
    /// <param name="minAmount">Optional minimum amount filter.</param>
    /// <param name="maxAmount">Optional maximum amount filter.</param>
    /// <param name="sortBy">Optional sort field.</param>
    /// <param name="ascending">Whether to sort in ascending order.</param>
    /// <param name="pageNumber">The page number to retrieve.</param>
    /// <param name="pageSize">The number of applications per page.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A paginated list of loan application summaries.</returns>
    Task<ApiResponse<PagedResult<LoanApplicationSummaryDto>>> GetQueueAsync(
        string? status = null,
        DateOnly? dateFrom = null,
        DateOnly? dateTo = null,
        decimal? minAmount = null,
        decimal? maxAmount = null,
        string? sortBy = null,
        bool ascending = true,
        int pageNumber = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the detailed view of a specific loan application.
    /// </summary>
    /// <param name="id">The unique identifier of the application.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The admin application detail.</returns>
    Task<ApiResponse<AdminApplicationDetailDto>> GetDetailAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Picks up a loan application for review.
    /// </summary>
    /// <param name="id">The unique identifier of the application.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The updated loan application detail.</returns>
    Task<ApiResponse<LoanApplicationDetailDto>> PickUpAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Reviews a loan application with an approval or rejection decision.
    /// </summary>
    /// <param name="id">The unique identifier of the application.</param>
    /// <param name="request">The review application request.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The updated loan application detail.</returns>
    Task<ApiResponse<LoanApplicationDetailDto>> ReviewAsync(
        Guid id,
        ReviewApplicationRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the full review details for a loan application.
    /// </summary>
    /// <param name="applicationId">The unique identifier of the application.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The full application review.</returns>
    Task<ApiResponse<ApplicationReviewDto>> GetApplicationFullReviewAsync(
        Guid applicationId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Performs a batch review of multiple loan applications.
    /// </summary>
    /// <param name="request">The batch review request.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The batch review result.</returns>
    Task<ApiResponse<BatchReviewResultDto>> BatchReviewAsync(
        BatchReviewRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Assigns a loan application to a specific reviewer.
    /// </summary>
    /// <param name="applicationId">The unique identifier of the application.</param>
    /// <param name="request">The assign application request.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The application assignment details.</returns>
    Task<ApiResponse<ApplicationAssignmentDto>> AssignApplicationAsync(
        Guid applicationId,
        AssignApplicationRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Requests additional information for a loan application.
    /// </summary>
    /// <param name="applicationId">The unique identifier of the application.</param>
    /// <param name="request">The request info request.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The request info result.</returns>
    Task<ApiResponse<RequestInfoResultDto>> RequestInfoAsync(
        Guid applicationId,
        RequestInfoRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Downloads the binary content of a document attached to a loan application.
    /// </summary>
    Task<DocumentDownload> DownloadDocumentAsync(
        Guid applicationId,
        Guid documentId,
        CancellationToken cancellationToken = default);
}
