namespace VelocityCredit.Application.Lending.Queries.Document;

/// <summary>
/// Result payload for document download queries — combines the streamed file
/// content with the metadata needed to set HTTP response headers
/// (Content-Type and Content-Disposition).
/// </summary>
/// <remarks>
/// The caller is responsible for disposing <see cref="Content"/>.
/// </remarks>
public sealed class DocumentContentResult
{
    /// <summary>Read-only stream containing the raw file bytes.</summary>
    public required Stream Content { get; init; }

    /// <summary>Original filename as uploaded by the user — used for Content-Disposition.</summary>
    public required string FileName { get; init; }

    /// <summary>Stored MIME type (validated via magic bytes on upload).</summary>
    public required string ContentType { get; init; }

    /// <summary>File size in bytes (for Content-Length).</summary>
    public long FileSizeBytes { get; init; }
}
