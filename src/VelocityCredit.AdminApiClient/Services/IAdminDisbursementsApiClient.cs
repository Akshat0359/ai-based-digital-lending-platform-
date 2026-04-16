using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Payments;

namespace VelocityCredit.AdminApiClient.Services;

/// <summary>
/// API client interface for admin disbursement management operations.
/// </summary>
public interface IAdminDisbursementsApiClient
{
    /// <summary>
    /// Initiates a disbursement for a loan.
    /// </summary>
    /// <param name="loanId">The unique identifier of the loan.</param>
    /// <param name="request">The disbursement request.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The disbursement transfer details.</returns>
    Task<ApiResponse<DisbursementTransferDto>> InitiateDisbursementAsync(
        Guid loanId,
        AdminDisbursementRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the disbursement details for a specific loan.
    /// </summary>
    /// <param name="loanId">The unique identifier of the loan.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The disbursement transfer details.</returns>
    Task<ApiResponse<DisbursementTransferDto>> GetDisbursementByLoanAsync(
        Guid loanId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a specific disbursement by its identifier.
    /// </summary>
    /// <param name="id">The unique identifier of the disbursement.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The disbursement transfer details.</returns>
    Task<ApiResponse<DisbursementTransferDto>> GetDisbursementAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Retries a failed disbursement.
    /// </summary>
    /// <param name="id">The unique identifier of the disbursement.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The disbursement transfer details.</returns>
    Task<ApiResponse<DisbursementTransferDto>> RetryDisbursementAsync(
        Guid id,
        CancellationToken cancellationToken = default);
}
