using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace VelocityCredit.ApiClient.Services;

/// <summary>
/// API client for document upload operations.
/// </summary>
public sealed class DocumentsApiClient : ApiClientServiceBase, IDocumentsApiClient
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DocumentsApiClient"/> class.
    /// </summary>
    public DocumentsApiClient(HttpClient httpClient, ILogger<DocumentsApiClient> logger)
        : base(httpClient, logger)
    {
    }

    /// <inheritdoc/>
    protected override string BasePath => "api/v1/documents";

    /// <inheritdoc/>
    public async Task<ApiResponse<DocumentDto>> UploadDocumentAsync(
        Guid ownerId,
        DocumentOwnerType ownerType,
        DocumentType documentType,
        Stream fileStream,
        string fileName,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(fileStream);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);

        using var content = new MultipartFormDataContent();

        var streamContent = new StreamContent(fileStream);
        streamContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);
        content.Add(streamContent, "file", fileName);
        content.Add(new StringContent(ownerId.ToString()), "ownerId");
        content.Add(new StringContent(ownerType.ToString()), "ownerType");
        content.Add(new StringContent(documentType.ToString()), "documentType");

        return await PostMultipartAsync<DocumentDto>("upload", content, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<DocumentDownloadResult> DownloadDocumentAsync(
        Guid documentId,
        CancellationToken cancellationToken = default)
    {
        var (bytes, contentType, fileName) = await GetRawAsync(
            $"{documentId}/download", cancellationToken);
        return new DocumentDownloadResult(bytes, contentType, fileName);
    }
}
