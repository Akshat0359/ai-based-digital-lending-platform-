using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;
using Microsoft.Extensions.Logging;

namespace VelocityCredit.AdminApiClient.Services;

/// <summary>
/// API client for admin borrower management operations.
/// </summary>
public sealed class AdminBorrowersApiClient : AdminApiClientServiceBase, IAdminBorrowersApiClient
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AdminBorrowersApiClient"/> class.
    /// </summary>
    /// <param name="httpClient">The HTTP client instance.</param>
    /// <param name="logger">The logger instance.</param>
    public AdminBorrowersApiClient(HttpClient httpClient, ILogger<AdminBorrowersApiClient> logger)
        : base(httpClient, logger)
    {
    }

    /// <inheritdoc />
    protected override string BasePath => "api/v1/admin/borrowers";

    /// <inheritdoc />
    public Task<ApiResponse<BorrowerProfileDto>> VerifyKycAsync(
        Guid borrowerId,
        CancellationToken cancellationToken = default)
        => PostAsync<object, BorrowerProfileDto>(
            $"{borrowerId}/kyc/verify",
            new { },
            cancellationToken);

    /// <inheritdoc />
    public Task<ApiResponse<BorrowerProfileDto>> RejectKycAsync(
        Guid borrowerId,
        RejectKycRequest request,
        CancellationToken cancellationToken = default)
        => PostAsync<RejectKycRequest, BorrowerProfileDto>(
            $"{borrowerId}/kyc/reject",
            request,
            cancellationToken);
}
