namespace VelocityCredit.Application.Abstractions;

/// <summary>
/// Abstraction for document file storage.
/// Development implementation: LocalFileDocumentStorageService (stores in uploads/{year}/{month}/).
/// Production implementation: AzureBlobDocumentStorageService (Phase 3+).
/// </summary>
public interface IDocumentStorageService
{
    /// <summary>
    /// Uploads a file to storage and returns the relative storage path.
    /// The file is stored with a UUID-based name to prevent path traversal.
    /// </summary>
    /// <param name="fileStream">The file stream to upload.</param>
    /// <param name="fileName">Original filename (used to extract extension only).</param>
    /// <param name="contentType">MIME type (already validated via magic bytes).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Relative storage path, e.g. "2026/04/3f7a1c2d-abc.pdf".</returns>
    Task<string> UploadAsync(Stream fileStream, string fileName, string contentType, CancellationToken ct = default);

    /// <summary>Downloads a file from storage by its relative storage path.</summary>
    Task<Stream> DownloadAsync(string storagePath, CancellationToken ct = default);

    /// <summary>Deletes a file from storage. Used as compensating action if DB save fails.</summary>
    Task DeleteAsync(string storagePath, CancellationToken ct = default);

    /// <summary>Returns true if the file exists at the given storage path.</summary>
    Task<bool> ExistsAsync(string storagePath, CancellationToken ct = default);
}
