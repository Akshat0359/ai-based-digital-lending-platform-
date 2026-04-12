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
    /// Uploads a document file for a loan application.
    /// </summary>
    /// <param name="applicationId">The loan application the document belongs to.</param>
    /// <param name="documentType">The type of document being uploaded.</param>
    /// <param name="fileStream">The file stream to upload.</param>
    /// <param name="fileName">The original file name (including extension).</param>
    /// <param name="contentType">The MIME content type (e.g. "application/pdf").</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task<ApiResponse<DocumentDto>> UploadDocumentAsync(
        Guid applicationId,
        DocumentType documentType,
        Stream fileStream,
        string fileName,
        string contentType,
        CancellationToken cancellationToken = default);
}
