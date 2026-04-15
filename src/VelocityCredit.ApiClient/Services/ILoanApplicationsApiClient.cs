using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.ApiClient.Services;

/// <summary>
/// API client interface for loan application lifecycle operations.
/// </summary>
public interface ILoanApplicationsApiClient
{
    /// <summary>
    /// Gets a filtered, sorted, paginated list of all loan applications (admin).
    /// </summary>
    Task<ApiResponse<PagedResult<LoanApplicationSummaryDto>>> GetApplicationsAsync(
        ApplicationStatus? status = null,
        DateTime? dateFrom = null,
        DateTime? dateTo = null,
        decimal? minAmount = null,
        decimal? maxAmount = null,
        string? sortBy = null,
        bool ascending = true,
        int pageNumber = 1,
        int pageSize = 10,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a paginated list of the authenticated borrower's loan applications.
    /// </summary>
    Task<ApiResponse<PagedResult<LoanApplicationSummaryDto>>> GetMyApplicationsAsync(
        int pageNumber = 1,
        int pageSize = 10,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the full detail of a single loan application.
    /// </summary>
    Task<ApiResponse<LoanApplicationDetailDto>> GetApplicationAsync(
        Guid applicationId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a new draft loan application.
    /// </summary>
    Task<ApiResponse<LoanApplicationDetailDto>> CreateApplicationAsync(
        CreateLoanApplicationRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Saves a wizard step's data without advancing the application status.
    /// </summary>
    Task<ApiResponse<LoanApplicationDetailDto>> SaveStepAsync(
        Guid applicationId,
        UpdateApplicationStepRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Submits a draft application for review.
    /// </summary>
    Task<ApiResponse<LoanApplicationDetailDto>> SubmitApplicationAsync(
        Guid applicationId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Cancels a draft or submitted application.
    /// </summary>
    Task<ApiResponse<LoanApplicationDetailDto>> CancelApplicationAsync(
        Guid applicationId,
        CancelApplicationRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Adds a guarantor to a draft application.
    /// </summary>
    Task<ApiResponse<GuarantorDto>> AddGuarantorAsync(
        Guid applicationId,
        AddGuarantorRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes a guarantor from a draft application.
    /// </summary>
    Task<ApiResponse<bool>> RemoveGuarantorAsync(
        Guid applicationId,
        Guid guarantorId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Reviews (approve or reject) a loan application.
    /// </summary>
    Task<ApiResponse<LoanApplicationDetailDto>> ReviewApplicationAsync(
        Guid applicationId,
        ReviewApplicationRequest request,
        CancellationToken cancellationToken = default);
}
