using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.AdminApiClient.Services;

/// <summary>
/// API client interface for admin borrower management operations.
/// </summary>
public interface IAdminBorrowersApiClient
{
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
}
