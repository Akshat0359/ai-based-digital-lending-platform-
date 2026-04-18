using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;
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
    public Task<ApiResponse<PagedResult<BorrowerSummaryDto>>> GetBorrowersAsync(
        KycStatus? kycStatus = null,
        string? search = null,
        int pageNumber = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var endpoint = $"?pageNumber={pageNumber}&pageSize={pageSize}";

        if (kycStatus.HasValue)
            endpoint += $"&kycStatus={kycStatus.Value}";

        if (!string.IsNullOrWhiteSpace(search))
            endpoint += $"&search={Uri.EscapeDataString(search)}";

        return GetAsync<PagedResult<BorrowerSummaryDto>>(endpoint, cancellationToken);
    }

    /// <inheritdoc />
    public Task<ApiResponse<BorrowerProfileDto>> GetBorrowerAsync(
        Guid borrowerId,
        CancellationToken cancellationToken = default)
        => GetAsync<BorrowerProfileDto>($"{borrowerId}", cancellationToken);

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

    /// <inheritdoc />
    public Task<ApiResponse<IReadOnlyList<DocumentDto>>> GetBorrowerDocumentsAsync(
        Guid borrowerId,
        CancellationToken cancellationToken = default)
        => GetAsync<IReadOnlyList<DocumentDto>>(
            $"{borrowerId}/documents", cancellationToken);

    /// <inheritdoc />
    public async Task<DocumentDownload> DownloadBorrowerDocumentAsync(
        Guid borrowerId,
        Guid documentId,
        CancellationToken cancellationToken = default)
    {
        var (bytes, contentType, fileName) = await GetRawAsync(
            $"{borrowerId}/documents/{documentId}/download", cancellationToken);
        return new DocumentDownload(bytes, contentType, fileName);
    }
}
