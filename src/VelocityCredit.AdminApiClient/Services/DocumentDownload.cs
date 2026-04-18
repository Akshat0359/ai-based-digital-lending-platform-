namespace VelocityCredit.AdminApiClient.Services;

/// <summary>
/// Byte-level document download payload returned by admin download endpoints.
/// Includes the HTTP <c>Content-Type</c> reported by the API and the original
/// file name extracted from the <c>Content-Disposition</c> header (if any).
/// </summary>
public sealed record DocumentDownload(byte[] Content, string ContentType, string? FileName);
