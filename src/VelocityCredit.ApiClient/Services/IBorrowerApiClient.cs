using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.ApiClient.Services;

/// <summary>
/// API client interface for borrower profile and KYC operations.
/// </summary>
public interface IBorrowerApiClient
{
    /// <summary>
    /// Gets the authenticated user's borrower profile.
    /// </summary>
    Task<ApiResponse<BorrowerProfileDto>> GetProfileAsync(
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a new borrower profile for the authenticated user.
    /// </summary>
    Task<ApiResponse<BorrowerProfileDto>> CreateProfileAsync(
        CreateBorrowerProfileRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates the authenticated user's borrower profile.
    /// </summary>
    Task<ApiResponse<BorrowerProfileDto>> UpdateProfileAsync(
        UpdateBorrowerProfileRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Submits the borrower's profile for KYC verification.
    /// </summary>
    Task<ApiResponse<BorrowerProfileDto>> SubmitKycAsync(
        CancellationToken cancellationToken = default);
}
