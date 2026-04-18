using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.ApiClient.Services;

/// <summary>
/// API client interface for document upload operations.
/// </summary>
public interface IDocumentsApiClient
{
    /// <summary>
    /// Uploads a document file for a borrower profile or loan application.
    /// </summary>
    /// <param name="ownerId">ID of the owning entity (borrower profile ID or loan application ID).</param>
    /// <param name="ownerType">The type of owner: <see cref="DocumentOwnerType.Borrower"/> or <see cref="DocumentOwnerType.LoanApplication"/>.</param>
    /// <param name="documentType">The type of document being uploaded.</param>
    /// <param name="fileStream">The file stream to upload.</param>
    /// <param name="fileName">The original file name (including extension).</param>
    /// <param name="contentType">The MIME content type (e.g. "application/pdf").</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task<ApiResponse<DocumentDto>> UploadDocumentAsync(
        Guid ownerId,
        DocumentOwnerType ownerType,
        DocumentType documentType,
        Stream fileStream,
        string fileName,
        string contentType,
        CancellationToken cancellationToken = default);
}
