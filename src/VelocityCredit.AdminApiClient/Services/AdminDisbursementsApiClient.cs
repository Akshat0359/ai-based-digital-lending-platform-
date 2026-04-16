using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Payments;
using Microsoft.Extensions.Logging;

namespace VelocityCredit.AdminApiClient.Services;

/// <summary>
/// API client for admin disbursement management operations.
/// </summary>
public sealed class AdminDisbursementsApiClient : AdminApiClientServiceBase, IAdminDisbursementsApiClient
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AdminDisbursementsApiClient"/> class.
    /// </summary>
    /// <param name="httpClient">The HTTP client instance.</param>
    /// <param name="logger">The logger instance.</param>
    public AdminDisbursementsApiClient(HttpClient httpClient, ILogger<AdminDisbursementsApiClient> logger)
        : base(httpClient, logger)
    {
    }

    /// <inheritdoc />
    protected override string BasePath => "api/v1/admin";

    /// <inheritdoc />
    public Task<ApiResponse<DisbursementTransferDto>> InitiateDisbursementAsync(
        Guid loanId,
        AdminDisbursementRequest request,
        CancellationToken cancellationToken = default)
        => PostAsync<AdminDisbursementRequest, DisbursementTransferDto>(
            $"loans/{loanId}/disburse",
            request,
            cancellationToken);

    /// <inheritdoc />
    public Task<ApiResponse<DisbursementTransferDto>> GetDisbursementByLoanAsync(
        Guid loanId,
        CancellationToken cancellationToken = default)
        => GetAsync<DisbursementTransferDto>(
            $"disbursements/by-loan/{loanId}",
            cancellationToken);

    /// <inheritdoc />
    public Task<ApiResponse<DisbursementTransferDto>> GetDisbursementAsync(
        Guid id,
        CancellationToken cancellationToken = default)
        => GetAsync<DisbursementTransferDto>(
            $"disbursements/{id}",
            cancellationToken);

    /// <inheritdoc />
    public Task<ApiResponse<DisbursementTransferDto>> RetryDisbursementAsync(
        Guid id,
        CancellationToken cancellationToken = default)
        => PostAsync<object, DisbursementTransferDto>(
            $"disbursements/{id}/retry",
            new { },
            cancellationToken);
}
