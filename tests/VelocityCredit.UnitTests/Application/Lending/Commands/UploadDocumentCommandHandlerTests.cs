using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Repositories.Lending;
using VelocityCredit.Application.Lending.Commands.Document;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Enums;
using VelocityCredit.UnitTests.TestHelpers.Fixtures;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Lending.Commands;

[Trait("Category", "Unit")]
[Trait("Feature", "Lending")]
public class UploadDocumentCommandHandlerTests
{
    private const long MaxFileSize = 5 * 1024 * 1024; // 5 MB

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static UploadDocumentCommandHandler BuildHandler(
        CommandHandlerTestFixture<UploadDocumentCommandHandler> fixture,
        Mock<IDocumentStorageService>? storageMock = null)
    {
        storageMock ??= new Mock<IDocumentStorageService>();
        return fixture.WithHandlerFactory((uow, user, logger) =>
            new UploadDocumentCommandHandler(uow, storageMock.Object, user, logger))
            .CreateHandler();
    }

    private static UploadDocumentCommand ValidCommand(Guid ownerId) => new(
        OwnerId: ownerId,
        OwnerType: DocumentOwnerType.Borrower,
        DocumentType: DocumentType.Aadhaar,
        FileName: "aadhaar.pdf",
        ContentType: "application/pdf",
        FileSizeBytes: 100_000,
        FileStream: new MemoryStream(new byte[100_000]));

    // ── Happy Path ────────────────────────────────────────────────────────────

    [Fact]
    public async Task Handle_ValidPdfUpload_ReturnsSuccessWithDocumentDto()
    {
        // Arrange
        var userId  = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var command = ValidCommand(ownerId);

        var storageMock = new Mock<IDocumentStorageService>();
        storageMock.Setup(s => s.UploadAsync(
                command.FileStream, command.FileName, command.ContentType, It.IsAny<CancellationToken>()))
            .ReturnsAsync("2026/01/abc123.pdf");

        var fixture = SetupFixture(userId, storageMock);
        var result  = await BuildHandler(fixture, storageMock).Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value!.FileName.Should().Be("aadhaar.pdf");

    }

    [Theory]
    [InlineData("application/pdf", "doc.pdf")]
    [InlineData("image/jpeg",      "photo.jpg")]
    [InlineData("image/png",       "scan.png")]
    public async Task Handle_AllowedMimeTypes_ReturnsSuccess(string contentType, string fileName)
    {
        var userId  = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var command = ValidCommand(ownerId) with { ContentType = contentType, FileName = fileName };

        var storageMock = new Mock<IDocumentStorageService>();
        storageMock.Setup(s => s.UploadAsync(
                It.IsAny<Stream>(), It.IsAny<string>(), contentType, It.IsAny<CancellationToken>()))
            .ReturnsAsync("2026/01/stored.pdf");

        var fixture = SetupFixture(userId, storageMock);
        var result  = await BuildHandler(fixture, storageMock).Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
    }

    // ── Guard: File too large ─────────────────────────────────────────────────

    [Fact]
    public async Task Handle_FileTooLarge_ReturnsFailureWithoutCallingStorage()
    {
        var userId  = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var command = ValidCommand(ownerId) with { FileSizeBytes = MaxFileSize + 1 };

        var storageMock = new Mock<IDocumentStorageService>();
        var fixture     = SetupFixture(userId, storageMock);

        var result = await BuildHandler(fixture, storageMock).Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("exceeds maximum");
        storageMock.Verify(s => s.UploadAsync(
            It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    // ── Guard: Disallowed MIME type ───────────────────────────────────────────

    [Theory]
    [InlineData("application/octet-stream")]
    [InlineData("text/plain")]
    [InlineData("image/gif")]
    [InlineData("video/mp4")]
    public async Task Handle_DisallowedContentType_ReturnsFailureWithoutCallingStorage(string contentType)
    {
        var userId  = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var command = ValidCommand(ownerId) with { ContentType = contentType };

        var storageMock = new Mock<IDocumentStorageService>();
        var fixture     = SetupFixture(userId, storageMock);

        var result = await BuildHandler(fixture, storageMock).Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("not allowed");
        storageMock.Verify(s => s.UploadAsync(
            It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    // ── Compensating action: DB save failure ──────────────────────────────────

    [Fact]
    public async Task Handle_DbSaveThrows_DeletesUploadedFileAndRethrows()
    {
        var userId  = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var command = ValidCommand(ownerId);

        const string storedPath = "2026/01/orphan.pdf";

        var storageMock = new Mock<IDocumentStorageService>();
        storageMock.Setup(s => s.UploadAsync(
                It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(storedPath);
        storageMock.Setup(s => s.DeleteAsync(storedPath, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        // DB save throws
        var fixture = SetupFixture(userId, storageMock, saveThrows: true);

        var act = () => BuildHandler(fixture, storageMock).Handle(command, CancellationToken.None);

        await act.Should().ThrowAsync<Exception>();

        // Compensating delete must have been called
        storageMock.Verify(s => s.DeleteAsync(storedPath, It.IsAny<CancellationToken>()), Times.Once);
    }

    // ── Auth guard ────────────────────────────────────────────────────────────

    [Fact]
    public async Task Handle_UnauthenticatedUser_ThrowsUnauthorizedAccessException()
    {
        var fixture = new CommandHandlerTestFixture<UploadDocumentCommandHandler>()
            .WithUnauthenticatedUser();

        var storageMock = new Mock<IDocumentStorageService>();
        var command = ValidCommand(Guid.NewGuid());

        var act = () => BuildHandler(fixture, storageMock).Handle(command, CancellationToken.None);

        await act.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    // ── Repository interaction ────────────────────────────────────────────────

    [Fact]
    public async Task Handle_SuccessfulUpload_CallsDocumentAddAndSaveChanges()
    {
        var userId  = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var command = ValidCommand(ownerId);

        var storageMock = new Mock<IDocumentStorageService>();
        storageMock.Setup(s => s.UploadAsync(
                It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("2026/01/stored.pdf");

        var fixture = SetupFixture(userId, storageMock);
        await BuildHandler(fixture, storageMock).Handle(command, CancellationToken.None);

        fixture.MockUnitOfWork.Verify(u => u.Documents.AddAsync(
            It.IsAny<Document>(), It.IsAny<CancellationToken>()),
            Times.Once);
        fixture.MockUnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // ── Setup helper ──────────────────────────────────────────────────────────

    private static CommandHandlerTestFixture<UploadDocumentCommandHandler> SetupFixture(
        Guid userId,
        Mock<IDocumentStorageService> storageMock,
        bool saveThrows = false)
    {
        var fixture = new CommandHandlerTestFixture<UploadDocumentCommandHandler>()
            .WithAuthenticatedUser(userId);

        var document = new Document
        {
            Id = Guid.NewGuid(),
            OwnerId = Guid.NewGuid(),
            OwnerType = DocumentOwnerType.Borrower,
            DocumentType = DocumentType.Aadhaar,
            FileName = "aadhaar.pdf",
            StoredFileName = "abc123.pdf",
            ContentType = "application/pdf",
            FileSizeBytes = 100_000,
            StoragePath = "2026/01/abc123.pdf",
            CreatedAtUtc = DateTime.UtcNow
        };

        var mockDocRepo = new Mock<IDocumentRepository>();
        mockDocRepo.Setup(r => r.AddAsync(
                It.IsAny<Document>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(document);

        fixture.MockUnitOfWork.Setup(u => u.Documents).Returns(mockDocRepo.Object);

        if (saveThrows)
            fixture.MockUnitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("DB failure"));
        else
            fixture.MockUnitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(1);

        return fixture;
    }
}
