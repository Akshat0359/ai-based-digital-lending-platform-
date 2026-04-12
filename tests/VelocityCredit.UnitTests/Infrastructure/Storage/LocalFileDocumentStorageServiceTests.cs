using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using VelocityCredit.Infrastructure.Storage;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.Storage;

/// <summary>
/// Tests for LocalFileDocumentStorageService.
/// Uses real temp-directory I/O — no sample files needed; magic bytes are synthesised in-memory.
/// Each test gets an isolated temp directory that is deleted in Dispose.
/// </summary>
[Trait("Category", "Unit")]
[Trait("Feature", "DocumentStorage")]
public sealed class LocalFileDocumentStorageServiceTests : IDisposable
{
    // ── Magic byte headers ────────────────────────────────────────────────────
    private static readonly byte[] JpegHeader = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46];
    private static readonly byte[] PngHeader  = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] PdfHeader  = [0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x34]; // %PDF-1.4
    private static readonly byte[] InvalidHeader = [0x00, 0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07];

    private readonly string _tempDir;
    private readonly LocalFileDocumentStorageService _sut;
    private readonly Mock<ILogger<LocalFileDocumentStorageService>> _logger;

    public LocalFileDocumentStorageServiceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"vc-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);

        _logger = new Mock<ILogger<LocalFileDocumentStorageService>>();

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DocumentStorage:BasePath"] = _tempDir,
                ["DocumentStorage:MaxFileSizeBytes"] = "5242880"
            })
            .Build();

        _sut = new LocalFileDocumentStorageService(config, _logger.Object);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }

    // ── UploadAsync — Happy Path ──────────────────────────────────────────────

    [Fact]
    public async Task UploadAsync_ValidJpeg_StoresFileAndReturnsRelativePath()
    {
        // Arrange
        var stream = MakeStream(JpegHeader, 1024);

        // Act
        var path = await _sut.UploadAsync(stream, "photo.jpg", "image/jpeg");

        // Assert
        path.Should().NotBeNullOrEmpty();
        path.Should().MatchRegex(@"\d{4}[\\/]\d{2}[\\/][a-f0-9]{32}\.jpe?g");
        File.Exists(Path.Combine(_tempDir, path)).Should().BeTrue();
    }

    [Fact]
    public async Task UploadAsync_ValidPng_StoresFileAndReturnsRelativePath()
    {
        var stream = MakeStream(PngHeader, 512);
        var path = await _sut.UploadAsync(stream, "image.png", "image/png");

        path.Should().EndWith(".png");
        File.Exists(Path.Combine(_tempDir, path)).Should().BeTrue();
    }

    [Fact]
    public async Task UploadAsync_ValidPdf_StoresFileAndReturnsRelativePath()
    {
        var stream = MakeStream(PdfHeader, 2048);
        var path = await _sut.UploadAsync(stream, "document.pdf", "application/pdf");

        path.Should().EndWith(".pdf");
        File.Exists(Path.Combine(_tempDir, path)).Should().BeTrue();
    }

    [Fact]
    public async Task UploadAsync_StoresFileWithUuidName_NotOriginalName()
    {
        var stream = MakeStream(PdfHeader, 512);
        var path = await _sut.UploadAsync(stream, "my-secret-file.pdf", "application/pdf");

        Path.GetFileName(path).Should().NotContain("my-secret-file");
        // UUID hex: 32 hex chars + extension
        Path.GetFileNameWithoutExtension(path).Should().HaveLength(32);
    }

    [Fact]
    public async Task UploadAsync_CreatesYearMonthSubdirectory()
    {
        var stream = MakeStream(JpegHeader, 512);
        var path = await _sut.UploadAsync(stream, "test.jpg", "image/jpeg");

        var parts = path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        parts.Should().HaveCount(3); // year / month / filename
        int.Parse(parts[0]).Should().BeInRange(2000, 2100);
        int.Parse(parts[1]).Should().BeInRange(1, 12);
    }

    [Fact]
    public async Task UploadAsync_ContentIsPreservedIntact()
    {
        // Arrange — build a known payload
        var payload = PdfHeader.Concat(new byte[500]).ToArray();
        var stream = new MemoryStream(payload);

        // Act
        var path = await _sut.UploadAsync(stream, "doc.pdf", "application/pdf");

        // Assert — round-trip
        var stored = File.ReadAllBytes(Path.Combine(_tempDir, path));
        stored.Should().BeEquivalentTo(payload);
    }

    [Fact]
    public async Task UploadAsync_NonSeekableStream_StillUploadsCorrectly()
    {
        // Wrap in a non-seekable decorator
        var payload = PngHeader.Concat(new byte[256]).ToArray();
        var inner = new MemoryStream(payload);
        Stream nonSeekable = new NonSeekableStreamWrapper(inner);

        var path = await _sut.UploadAsync(nonSeekable, "img.png", "image/png");

        File.Exists(Path.Combine(_tempDir, path)).Should().BeTrue();
        var stored = File.ReadAllBytes(Path.Combine(_tempDir, path));
        stored.Should().BeEquivalentTo(payload);
    }

    // ── UploadAsync — Validation Guards ──────────────────────────────────────

    [Fact]
    public async Task UploadAsync_InvalidMagicBytes_ThrowsInvalidOperationException()
    {
        var stream = MakeStream(InvalidHeader, 512);

        var act = () => _sut.UploadAsync(stream, "bad.exe", "application/octet-stream");

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*not allowed*");
    }

    [Fact]
    public async Task UploadAsync_FileTooSmall_ThrowsInvalidOperationException()
    {
        // Only 2 bytes — less than the 3-byte minimum check
        var stream = new MemoryStream([0xFF, 0xD8]);

        var act = () => _sut.UploadAsync(stream, "tiny.jpg", "image/jpeg");

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*too small*");
    }

    [Fact]
    public async Task UploadAsync_FileTooLarge_ThrowsInvalidOperationException()
    {
        // Seekable stream with Length > MaxFileSizeBytes
        var bigStream = new MemoryStream(new byte[6 * 1024 * 1024]); // 6 MB

        var act = () => _sut.UploadAsync(bigStream, "big.pdf", "application/pdf");

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*exceeds*");
    }

    [Fact]
    public async Task UploadAsync_NullStream_ThrowsArgumentNullException()
    {
        var act = () => _sut.UploadAsync(null!, "doc.pdf", "application/pdf");
        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task UploadAsync_NullOrEmptyFileName_ThrowsArgumentException(string? fileName)
    {
        var stream = MakeStream(PdfHeader, 512);
        var act = () => _sut.UploadAsync(stream, fileName!, "application/pdf");
        await act.Should().ThrowAsync<ArgumentException>();
    }

    // ── DownloadAsync ─────────────────────────────────────────────────────────

    [Fact]
    public async Task DownloadAsync_ExistingFile_ReturnsReadableStream()
    {
        var stream = MakeStream(PdfHeader, 512);
        var path = await _sut.UploadAsync(stream, "doc.pdf", "application/pdf");

        var download = await _sut.DownloadAsync(path);

        download.Should().NotBeNull();
        download.CanRead.Should().BeTrue();
        download.Length.Should().BeGreaterThan(0);
        await download.DisposeAsync();
    }

    [Fact]
    public async Task DownloadAsync_NonExistentPath_ThrowsFileNotFoundException()
    {
        var fakePath = $"2026/01/doesnotexist.pdf";
        var act = () => _sut.DownloadAsync(fakePath);
        await act.Should().ThrowAsync<FileNotFoundException>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task DownloadAsync_NullOrEmptyPath_ThrowsArgumentException(string? path)
    {
        var act = () => _sut.DownloadAsync(path!);
        await act.Should().ThrowAsync<ArgumentException>();
    }

    // ── DeleteAsync ───────────────────────────────────────────────────────────

    [Fact]
    public async Task DeleteAsync_ExistingFile_RemovesFile()
    {
        var stream = MakeStream(JpegHeader, 256);
        var path = await _sut.UploadAsync(stream, "photo.jpg", "image/jpeg");
        File.Exists(Path.Combine(_tempDir, path)).Should().BeTrue();

        await _sut.DeleteAsync(path);

        File.Exists(Path.Combine(_tempDir, path)).Should().BeFalse();
    }

    [Fact]
    public async Task DeleteAsync_NonExistentFile_DoesNotThrow()
    {
        var act = () => _sut.DeleteAsync("2026/01/ghost.pdf");
        await act.Should().NotThrowAsync();
    }

    // ── ExistsAsync ───────────────────────────────────────────────────────────

    [Fact]
    public async Task ExistsAsync_AfterUpload_ReturnsTrue()
    {
        var stream = MakeStream(PngHeader, 256);
        var path = await _sut.UploadAsync(stream, "img.png", "image/png");

        var exists = await _sut.ExistsAsync(path);

        exists.Should().BeTrue();
    }

    [Fact]
    public async Task ExistsAsync_AfterDelete_ReturnsFalse()
    {
        var stream = MakeStream(PngHeader, 256);
        var path = await _sut.UploadAsync(stream, "img.png", "image/png");
        await _sut.DeleteAsync(path);

        var exists = await _sut.ExistsAsync(path);

        exists.Should().BeFalse();
    }

    [Fact]
    public async Task ExistsAsync_ForNonExistentPath_ReturnsFalse()
    {
        var exists = await _sut.ExistsAsync("2026/01/nope.pdf");
        exists.Should().BeFalse();
    }

    // ── Path Traversal Guard ──────────────────────────────────────────────────

    [Theory]
    [InlineData("../escape.pdf")]
    [InlineData("../../etc/passwd")]
    [InlineData("..\\..\\windows\\system32\\evil.pdf")]
    public async Task DownloadAsync_PathTraversalAttempt_ThrowsUnauthorizedAccessException(string maliciousPath)
    {
        var act = () => _sut.DownloadAsync(maliciousPath);
        await act.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Theory]
    [InlineData("../escape.pdf")]
    [InlineData("../../etc/passwd")]
    public async Task DeleteAsync_PathTraversalAttempt_ThrowsUnauthorizedAccessException(string maliciousPath)
    {
        var act = () => _sut.DeleteAsync(maliciousPath);
        await act.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    // ── Configuration Guard ───────────────────────────────────────────────────

    [Fact]
    public void Constructor_MissingBasePath_ThrowsInvalidOperationException()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>()) // no BasePath
            .Build();

        var act = () => new LocalFileDocumentStorageService(config, _logger.Object);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*DocumentStorage:BasePath*");
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    /// <summary>Creates a MemoryStream starting with the given magic bytes, padded to totalSize.</summary>
    private static MemoryStream MakeStream(byte[] magic, int totalSize)
    {
        var data = new byte[Math.Max(totalSize, magic.Length)];
        magic.CopyTo(data, 0);
        return new MemoryStream(data);
    }

    /// <summary>Wraps a stream to make CanSeek return false, simulating HTTP request bodies.</summary>
    private sealed class NonSeekableStreamWrapper : Stream
    {
        private readonly Stream _inner;
        public NonSeekableStreamWrapper(Stream inner) => _inner = inner;

        public override bool CanRead  => _inner.CanRead;
        public override bool CanSeek  => false;
        public override bool CanWrite => false;
        public override long Length   => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count) =>
            _inner.Read(buffer, offset, count);

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken ct) =>
            _inner.ReadAsync(buffer, offset, count, ct);

        public override void Flush() => _inner.Flush();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing) _inner.Dispose();
            base.Dispose(disposing);
        }
    }
}
