using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.AdminApiClient.Services;

/// <summary>
/// API client interface for admin loan management operations.
/// </summary>
public interface IAdminLoansApiClient
{
    /// <summary>
    /// Disburses a loan.
    /// </summary>
    /// <param name="loanId">The unique identifier of the loan.</param>
    /// <param name="request">The disbursement request.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The updated loan details.</returns>
    Task<ApiResponse<LoanDetailDto>> DisburseAsync(
        Guid loanId,
        MarkLoanDisbursedRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Verifies a document associated with a loan.
    /// </summary>
    /// <param name="loanId">The unique identifier of the loan.</param>
    /// <param name="documentId">The unique identifier of the document.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The verified document.</returns>
    Task<ApiResponse<DocumentDto>> VerifyDocumentAsync(
        Guid loanId,
        Guid documentId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Rejects a document associated with a loan.
    /// </summary>
    /// <param name="loanId">The unique identifier of the loan.</param>
    /// <param name="documentId">The unique identifier of the document.</param>
    /// <param name="request">The reject document request containing the rejection reason.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The rejected document.</returns>
    Task<ApiResponse<DocumentDto>> RejectDocumentAsync(
        Guid loanId,
        Guid documentId,
        RejectDocumentRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Downloads the binary content of a document attached to a loan.
    /// </summary>
    /// <param name="loanId">The loan identifier.</param>
    /// <param name="documentId">The document identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Raw bytes of the file and the server-reported Content-Type.</returns>
    Task<DocumentDownload> DownloadDocumentAsync(
        Guid loanId,
        Guid documentId,
        CancellationToken cancellationToken = default);
}
