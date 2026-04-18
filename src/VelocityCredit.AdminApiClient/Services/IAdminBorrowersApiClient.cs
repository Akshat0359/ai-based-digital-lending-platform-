using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.AdminApiClient.Services;

/// <summary>
/// API client interface for admin borrower management operations.
/// </summary>
public interface IAdminBorrowersApiClient
{
    /// <summary>
    /// Returns the paged admin borrower queue, optionally filtered by KYC status
    /// and/or a free-text search across name / email / phone / PAN.
    /// </summary>
    Task<ApiResponse<PagedResult<BorrowerSummaryDto>>> GetBorrowersAsync(
        KycStatus? kycStatus = null,
        string? search = null,
        int pageNumber = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the full borrower profile for a single borrower (admin view).
    /// </summary>
    Task<ApiResponse<BorrowerProfileDto>> GetBorrowerAsync(
        Guid borrowerId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Verifies the KYC for a borrower.
    /// </summary>
    /// <param name="borrowerId">The unique identifier of the borrower.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The updated borrower profile.</returns>
    Task<ApiResponse<BorrowerProfileDto>> VerifyKycAsync(
        Guid borrowerId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Rejects the KYC for a borrower.
    /// </summary>
    /// <param name="borrowerId">The unique identifier of the borrower.</param>
    /// <param name="request">The reject KYC request containing the rejection reason.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The updated borrower profile.</returns>
    Task<ApiResponse<BorrowerProfileDto>> RejectKycAsync(
        Guid borrowerId,
        RejectKycRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists every document uploaded by a borrower (typically their KYC
    /// documents) so an admin can review them alongside the profile.
    /// </summary>
    Task<ApiResponse<IReadOnlyList<DocumentDto>>> GetBorrowerDocumentsAsync(
        Guid borrowerId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Downloads the binary content of a borrower-owned document (e.g. PAN
    /// card, Aadhaar) so the admin reviewer can inspect the uploaded file.
    /// </summary>
    Task<DocumentDownload> DownloadBorrowerDocumentAsync(
        Guid borrowerId,
        Guid documentId,
        CancellationToken cancellationToken = default);
}
