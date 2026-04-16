using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Payments;

namespace VelocityCredit.AdminApiClient.Services;

/// <summary>
/// API client interface for admin payment management operations.
/// </summary>
public interface IAdminPaymentsApiClient
{
    /// <summary>
    /// Gets a paginated list of payments with optional filtering.
    /// </summary>
    /// <param name="status">Optional status filter.</param>
    /// <param name="loanId">Optional loan identifier filter.</param>
    /// <param name="pageNumber">The page number to retrieve.</param>
    /// <param name="pageSize">The number of payments per page.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A paginated list of payment summaries.</returns>
    Task<ApiResponse<PagedResult<PaymentSummaryDto>>> ListPaymentsAsync(
        string? status = null,
        Guid? loanId = null,
        int pageNumber = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the details of a specific payment.
    /// </summary>
    /// <param name="id">The unique identifier of the payment.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The payment detail.</returns>
    Task<ApiResponse<PaymentDetailDto>> GetPaymentAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Refunds a specific payment.
    /// </summary>
    /// <param name="id">The unique identifier of the payment.</param>
    /// <param name="request">The refund request.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The updated payment detail.</returns>
    Task<ApiResponse<PaymentDetailDto>> RefundAsync(
        Guid id,
        AdminRefundRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Reconciles a specific payment.
    /// </summary>
    /// <param name="id">The unique identifier of the payment.</param>
    /// <param name="request">The reconciliation request.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The updated payment detail.</returns>
    Task<ApiResponse<PaymentDetailDto>> ReconcileAsync(
        Guid id,
        AdminReconcileRequest request,
        CancellationToken cancellationToken = default);
}
