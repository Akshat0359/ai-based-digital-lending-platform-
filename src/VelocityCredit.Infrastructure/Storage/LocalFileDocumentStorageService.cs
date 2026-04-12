using VelocityCredit.Application.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace VelocityCredit.Infrastructure.Storage;

/// <summary>
/// Stores documents on the local file system under {BasePath}/{year}/{month}/{guid}.{ext}.
/// Validates magic bytes for JPEG, PNG, and PDF before writing.
/// Intended for development; replace with AzureBlobDocumentStorageService in production.
/// </summary>
public sealed class LocalFileDocumentStorageService : IDocumentStorageService
{
    private static readonly byte[] JpegMagic = [0xFF, 0xD8, 0xFF];
    private static readonly byte[] PngMagic  = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] PdfMagic  = [0x25, 0x50, 0x44, 0x46]; // %PDF

    private readonly string _basePath;
    private readonly long _maxFileSizeBytes;
    private readonly ILogger<LocalFileDocumentStorageService> _logger;

    public LocalFileDocumentStorageService(
        IConfiguration configuration,
        ILogger<LocalFileDocumentStorageService> logger)
    {
        _logger = logger;
        _basePath = configuration["DocumentStorage:BasePath"]
            ?? throw new InvalidOperationException("DocumentStorage:BasePath is not configured.");
        _maxFileSizeBytes = configuration.GetValue<long>("DocumentStorage:MaxFileSizeBytes", 5_242_880L); // 5 MB
    }

    public async Task<string> UploadAsync(
        Stream fileStream, string originalFileName, string contentType,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(fileStream);
        ArgumentException.ThrowIfNullOrWhiteSpace(originalFileName);

        // ── Size guard ────────────────────────────────────────────────────────
        if (fileStream.CanSeek && fileStream.Length > _maxFileSizeBytes)
            throw new InvalidOperationException(
                $"File size {fileStream.Length} bytes exceeds the maximum allowed {_maxFileSizeBytes} bytes.");

        // ── Read magic bytes (peek first 8 bytes) ─────────────────────────────
        var header = new byte[8];
        var bytesRead = await fileStream.ReadAsync(header, cancellationToken);
        if (bytesRead < 3)
            throw new InvalidOperationException("File is too small to be a valid document.");

        ValidateMagicBytes(header);

        // Reset stream if seekable, otherwise we've already consumed 8 bytes
        if (fileStream.CanSeek)
            fileStream.Seek(0, SeekOrigin.Begin);
        else
        {
            // Non-seekable: prepend the peeked bytes back via a combined stream
            fileStream = new CombinedStream(header.AsMemory(0, bytesRead), fileStream);
        }

        // ── Build destination path ────────────────────────────────────────────
        var now = DateTime.UtcNow;
        var extension = GetSafeExtension(originalFileName);
        var storedFileName = $"{Guid.NewGuid():N}{extension}";
        var relativePath = Path.Combine(now.Year.ToString(), now.Month.ToString("D2"), storedFileName);
        var absolutePath = Path.Combine(_basePath, relativePath);

        Directory.CreateDirectory(Path.GetDirectoryName(absolutePath)!);

        // ── Write file ────────────────────────────────────────────────────────
        await using var output = new FileStream(absolutePath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await fileStream.CopyToAsync(output, cancellationToken);

        _logger.LogInformation("Document uploaded: {RelativePath} ({ContentType})", relativePath, contentType);
        return relativePath;
    }

    public Task<Stream> DownloadAsync(string storagePath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(storagePath);
        var absolutePath = ResolveSafePath(storagePath);

        if (!File.Exists(absolutePath))
            throw new FileNotFoundException("Document not found.", absolutePath);

        Stream stream = new FileStream(absolutePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        return Task.FromResult(stream);
    }

    public Task DeleteAsync(string storagePath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(storagePath);
        var absolutePath = ResolveSafePath(storagePath);

        if (File.Exists(absolutePath))
        {
            File.Delete(absolutePath);
            _logger.LogInformation("Document deleted: {StoragePath}", storagePath);
        }

        return Task.CompletedTask;
    }

    public Task<bool> ExistsAsync(string storagePath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(storagePath);
        var absolutePath = ResolveSafePath(storagePath);
        return Task.FromResult(File.Exists(absolutePath));
    }

    // ── Private Helpers ───────────────────────────────────────────────────────

    private static void ValidateMagicBytes(byte[] header)
    {
        if (StartsWith(header, JpegMagic)) return;
        if (StartsWith(header, PngMagic))  return;
        if (StartsWith(header, PdfMagic))  return;

        throw new InvalidOperationException(
            "File type is not allowed. Only JPEG, PNG, and PDF files are accepted.");
    }

    private static bool StartsWith(byte[] source, byte[] pattern)
    {
        if (source.Length < pattern.Length) return false;
        for (var i = 0; i < pattern.Length; i++)
            if (source[i] != pattern[i]) return false;
        return true;
    }

    /// <summary>
    /// Returns the file extension (with dot) for known types, or empty string.
    /// Prevents path traversal via crafted file names.
    /// </summary>
    private static string GetSafeExtension(string fileName)
    {
        var ext = Path.GetExtension(fileName)?.ToLowerInvariant() ?? string.Empty;
        return ext is ".jpg" or ".jpeg" or ".png" or ".pdf" ? ext : string.Empty;
    }

    /// <summary>
    /// Resolves storagePath relative to _basePath and guards against path traversal.
    /// </summary>
    private string ResolveSafePath(string storagePath)
    {
        // Normalize both forward slashes and backslashes so traversal checks work cross-platform
        var normalized = storagePath.Replace('\\', Path.DirectorySeparatorChar)
                                    .Replace('/', Path.DirectorySeparatorChar)
                                    .TrimStart(Path.DirectorySeparatorChar);

        var fullPath = Path.GetFullPath(Path.Combine(_basePath, normalized));
        var baseFullPath = Path.GetFullPath(_basePath);

        if (!fullPath.StartsWith(baseFullPath + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(fullPath, baseFullPath, StringComparison.OrdinalIgnoreCase))
        {
            throw new UnauthorizedAccessException(
                $"Access to path '{storagePath}' is not allowed outside the storage base path.");
        }

        return fullPath;
    }

    // ── CombinedStream (for non-seekable streams) ─────────────────────────────

    /// <summary>
    /// Wraps a non-seekable stream, prepending bytes that were already read for magic-byte inspection.
    /// </summary>
    private sealed class CombinedStream : Stream
    {
        private readonly Memory<byte> _prefix;
        private int _prefixOffset;
        private readonly Stream _inner;

        public CombinedStream(Memory<byte> prefix, Stream inner)
        {
            _prefix = prefix;
            _inner = inner;
        }

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override int Read(byte[] buffer, int offset, int count)
        {
            var remaining = _prefix.Length - _prefixOffset;
            if (remaining > 0)
            {
                var toCopy = Math.Min(remaining, count);
                _prefix.Span.Slice(_prefixOffset, toCopy).CopyTo(buffer.AsSpan(offset, toCopy));
                _prefixOffset += toCopy;
                return toCopy;
            }
            return _inner.Read(buffer, offset, count);
        }

        public override async Task<int> ReadAsync(
            byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            var remaining = _prefix.Length - _prefixOffset;
            if (remaining > 0)
            {
                var toCopy = Math.Min(remaining, count);
                _prefix.Span.Slice(_prefixOffset, toCopy).CopyTo(buffer.AsSpan(offset, toCopy));
                _prefixOffset += toCopy;
                return toCopy;
            }
            return await _inner.ReadAsync(buffer, offset, count, cancellationToken);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _inner.Dispose();
            base.Dispose(disposing);
        }
    }
}
