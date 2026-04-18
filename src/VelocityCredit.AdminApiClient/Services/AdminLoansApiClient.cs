using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;
using Microsoft.Extensions.Logging;

namespace VelocityCredit.AdminApiClient.Services;

/// <summary>
/// API client for admin loan management operations.
/// </summary>
public sealed class AdminLoansApiClient : AdminApiClientServiceBase, IAdminLoansApiClient
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AdminLoansApiClient"/> class.
    /// </summary>
    /// <param name="httpClient">The HTTP client instance.</param>
    /// <param name="logger">The logger instance.</param>
    public AdminLoansApiClient(HttpClient httpClient, ILogger<AdminLoansApiClient> logger)
        : base(httpClient, logger)
    {
    }

    /// <inheritdoc />
    protected override string BasePath => "api/v1/admin/loans";

    /// <inheritdoc />
    public Task<ApiResponse<LoanDetailDto>> DisburseAsync(
        Guid loanId,
        MarkLoanDisbursedRequest request,
        CancellationToken cancellationToken = default)
        => PostAsync<MarkLoanDisbursedRequest, LoanDetailDto>(
            $"{loanId}/disburse",
            request,
            cancellationToken);

    /// <inheritdoc />
    public Task<ApiResponse<DocumentDto>> VerifyDocumentAsync(
        Guid loanId,
        Guid documentId,
        CancellationToken cancellationToken = default)
        => PostAsync<object, DocumentDto>(
            $"{loanId}/documents/{documentId}/verify",
            new { },
            cancellationToken);

    /// <inheritdoc />
    public Task<ApiResponse<DocumentDto>> RejectDocumentAsync(
        Guid loanId,
        Guid documentId,
        RejectDocumentRequest request,
        CancellationToken cancellationToken = default)
        => PostAsync<RejectDocumentRequest, DocumentDto>(
            $"{loanId}/documents/{documentId}/reject",
            request,
            cancellationToken);

    /// <inheritdoc />
    public async Task<DocumentDownload> DownloadDocumentAsync(
        Guid loanId,
        Guid documentId,
        CancellationToken cancellationToken = default)
    {
        var (bytes, contentType, fileName) = await GetRawAsync(
            $"{loanId}/documents/{documentId}/download", cancellationToken);
        return new DocumentDownload(bytes, contentType, fileName);
    }
}
