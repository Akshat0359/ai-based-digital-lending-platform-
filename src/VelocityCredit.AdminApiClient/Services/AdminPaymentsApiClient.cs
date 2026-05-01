using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Payments;
using Microsoft.Extensions.Logging;

namespace VelocityCredit.AdminApiClient.Services;

/// <summary>
/// API client for admin payment management operations.
/// </summary>
public sealed class AdminPaymentsApiClient : AdminApiClientServiceBase, IAdminPaymentsApiClient
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AdminPaymentsApiClient"/> class.
    /// </summary>
    /// <param name="httpClient">The HTTP client instance.</param>
    /// <param name="logger">The logger instance.</param>
    public AdminPaymentsApiClient(HttpClient httpClient, ILogger<AdminPaymentsApiClient> logger)
        : base(httpClient, logger)
    {
    }

    /// <inheritdoc />
    protected override string BasePath => "api/v1/admin/payments";

    /// <inheritdoc />
    public Task<ApiResponse<PagedResult<PaymentSummaryDto>>> ListPaymentsAsync(
        string? status = null,
        Guid? loanId = null,
        int pageNumber = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var endpoint = $"?pageNumber={pageNumber}&pageSize={pageSize}";

        if (!string.IsNullOrWhiteSpace(status))
            endpoint += $"&status={Uri.EscapeDataString(status)}";

        if (loanId.HasValue)
            endpoint += $"&loanId={loanId.Value}";

        return GetAsync<PagedResult<PaymentSummaryDto>>(endpoint, cancellationToken);
    }

    /// <inheritdoc />
    public Task<ApiResponse<PaymentDetailDto>> GetPaymentAsync(
        Guid id,
        CancellationToken cancellationToken = default)
        => GetAsync<PaymentDetailDto>(
            $"{id}",
            cancellationToken);

    /// <inheritdoc />
    public Task<ApiResponse<PaymentDetailDto>> RefundAsync(
        Guid id,
        AdminRefundRequest request,
        CancellationToken cancellationToken = default)
        => PostAsync<AdminRefundRequest, PaymentDetailDto>(
            $"{id}/refund",
            request,
            cancellationToken);

    /// <inheritdoc />
    public Task<ApiResponse<PaymentDetailDto>> ReconcileAsync(
        Guid id,
        AdminReconcileRequest request,
        CancellationToken cancellationToken = default)
        => PostAsync<AdminReconcileRequest, PaymentDetailDto>(
            $"{id}/reconcile",
            request,
            cancellationToken);

    /// <inheritdoc />
    public Task<ApiResponse<PagedResult<RefundDto>>> ListRefundsAsync(
        Domain.Enums.RefundStatus? status = null,
        DateTime? initiatedFrom = null,
        DateTime? initiatedTo = null,
        int pageNumber = 1,
        int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        var endpoint = $"refunds?pageNumber={pageNumber}&pageSize={pageSize}";
        if (status.HasValue) endpoint += $"&status={status.Value}";
        if (initiatedFrom.HasValue)
            endpoint += $"&initiatedFrom={Uri.EscapeDataString(initiatedFrom.Value.ToString("o"))}";
        if (initiatedTo.HasValue)
            endpoint += $"&initiatedTo={Uri.EscapeDataString(initiatedTo.Value.ToString("o"))}";
        return GetAsync<PagedResult<RefundDto>>(endpoint, cancellationToken);
    }

    /// <inheritdoc />
    public Task<ApiResponse<RefundDto>> GetRefundAsync(
        Guid refundId, CancellationToken cancellationToken = default)
        => GetAsync<RefundDto>($"refunds/{refundId}", cancellationToken);

    /// <inheritdoc />
    public Task<ApiResponse<List<RefundDto>>> GetPaymentRefundsAsync(
        Guid paymentId, CancellationToken cancellationToken = default)
        => GetAsync<List<RefundDto>>($"{paymentId}/refunds", cancellationToken);
}
