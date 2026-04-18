using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Repositories.Lending;
using VelocityCredit.Application.Lending.Queries.Document;
using VelocityCredit.Domain.Enums;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Lending.Queries.Document;

/// <summary>
/// Tests for <see cref="GetAdminDocumentContentQueryHandler"/> — verifies the
/// admin download handler streams file content when present, and fails cleanly
/// when either the metadata row or the on-disk file is missing.
/// </summary>
[Trait("Category", "Unit")]
[Trait("Feature", "Lending")]
public class GetAdminDocumentContentQueryHandlerTests
{
    [Fact]
    public async Task Handle_WhenDocumentNotFound_ReturnsFailure()
    {
        var uow = new Mock<IUnitOfWork>();
        var docRepo = new Mock<IDocumentRepository>();
        docRepo.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
               .ReturnsAsync((VelocityCredit.Domain.Entities.Lending.Document?)null);
        uow.Setup(u => u.Documents).Returns(docRepo.Object);

        var storage = new Mock<IDocumentStorageService>();
        var handler = new GetAdminDocumentContentQueryHandler(
            uow.Object, storage.Object,
            new Mock<ILogger<GetAdminDocumentContentQueryHandler>>().Object);

        var result = await handler.Handle(
            new GetAdminDocumentContentQuery(Guid.NewGuid()), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("not found");
        storage.Verify(s => s.DownloadAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenFileMissingFromStorage_ReturnsFailure()
    {
        var doc = BuildDocument();
        var uow = BuildUnitOfWorkReturning(doc);

        var storage = new Mock<IDocumentStorageService>();
        storage.Setup(s => s.ExistsAsync(doc.StoragePath, It.IsAny<CancellationToken>()))
               .ReturnsAsync(false);

        var handler = new GetAdminDocumentContentQueryHandler(
            uow.Object, storage.Object,
            new Mock<ILogger<GetAdminDocumentContentQueryHandler>>().Object);

        var result = await handler.Handle(
            new GetAdminDocumentContentQuery(doc.Id), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("missing");
    }

    [Fact]
    public async Task Handle_WhenSucceeds_ReturnsStreamAndMetadata()
    {
        var doc = BuildDocument();
        var uow = BuildUnitOfWorkReturning(doc);

        var stream = new MemoryStream([1, 2, 3]);
        var storage = new Mock<IDocumentStorageService>();
        storage.Setup(s => s.ExistsAsync(doc.StoragePath, It.IsAny<CancellationToken>()))
               .ReturnsAsync(true);
        storage.Setup(s => s.DownloadAsync(doc.StoragePath, It.IsAny<CancellationToken>()))
               .ReturnsAsync(stream);

        var handler = new GetAdminDocumentContentQueryHandler(
            uow.Object, storage.Object,
            new Mock<ILogger<GetAdminDocumentContentQueryHandler>>().Object);

        var result = await handler.Handle(
            new GetAdminDocumentContentQuery(doc.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value!.Content.Should().BeSameAs(stream);
        result.Value.FileName.Should().Be(doc.FileName);
        result.Value.ContentType.Should().Be(doc.ContentType);
        result.Value.FileSizeBytes.Should().Be(doc.FileSizeBytes);
    }

    [Fact]
    public async Task Handle_WhenContentTypeBlank_DefaultsToOctetStream()
    {
        var doc = BuildDocument(contentType: "");
        var uow = BuildUnitOfWorkReturning(doc);

        var storage = new Mock<IDocumentStorageService>();
        storage.Setup(s => s.ExistsAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
               .ReturnsAsync(true);
        storage.Setup(s => s.DownloadAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
               .ReturnsAsync(new MemoryStream());

        var handler = new GetAdminDocumentContentQueryHandler(
            uow.Object, storage.Object,
            new Mock<ILogger<GetAdminDocumentContentQueryHandler>>().Object);

        var result = await handler.Handle(
            new GetAdminDocumentContentQuery(doc.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value!.ContentType.Should().Be("application/octet-stream");
    }

    // ── Scoping via ExpectedOwner{Type,Id} ────────────────────────────────────

    [Fact]
    public async Task Handle_WhenExpectedOwnerMatches_Succeeds()
    {
        var borrowerId = Guid.NewGuid();
        var doc = BuildDocument();
        doc.OwnerType = DocumentOwnerType.Borrower;
        doc.OwnerId = borrowerId;

        var uow = BuildUnitOfWorkReturning(doc);
        var storage = new Mock<IDocumentStorageService>();
        storage.Setup(s => s.ExistsAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
               .ReturnsAsync(true);
        storage.Setup(s => s.DownloadAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
               .ReturnsAsync(new MemoryStream([1]));

        var handler = new GetAdminDocumentContentQueryHandler(
            uow.Object, storage.Object,
            new Mock<ILogger<GetAdminDocumentContentQueryHandler>>().Object);

        var result = await handler.Handle(
            new GetAdminDocumentContentQuery(
                doc.Id,
                ExpectedOwnerType: DocumentOwnerType.Borrower,
                ExpectedOwnerId: borrowerId),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_WhenExpectedOwnerIdMismatches_ReturnsNotFoundWithoutStreaming()
    {
        var doc = BuildDocument();
        doc.OwnerType = DocumentOwnerType.Borrower;
        doc.OwnerId = Guid.NewGuid();

        var uow = BuildUnitOfWorkReturning(doc);
        var storage = new Mock<IDocumentStorageService>();

        var handler = new GetAdminDocumentContentQueryHandler(
            uow.Object, storage.Object,
            new Mock<ILogger<GetAdminDocumentContentQueryHandler>>().Object);

        var result = await handler.Handle(
            new GetAdminDocumentContentQuery(
                doc.Id,
                ExpectedOwnerType: DocumentOwnerType.Borrower,
                ExpectedOwnerId: Guid.NewGuid()), // different borrower
            CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("not found");
        storage.Verify(s => s.DownloadAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenExpectedOwnerTypeMismatches_ReturnsNotFoundWithoutStreaming()
    {
        var ownerId = Guid.NewGuid();
        var doc = BuildDocument();
        doc.OwnerType = DocumentOwnerType.LoanApplication;
        doc.OwnerId = ownerId;

        var uow = BuildUnitOfWorkReturning(doc);
        var storage = new Mock<IDocumentStorageService>();

        var handler = new GetAdminDocumentContentQueryHandler(
            uow.Object, storage.Object,
            new Mock<ILogger<GetAdminDocumentContentQueryHandler>>().Object);

        var result = await handler.Handle(
            new GetAdminDocumentContentQuery(
                doc.Id,
                ExpectedOwnerType: DocumentOwnerType.Borrower, // wrong type
                ExpectedOwnerId: ownerId),
            CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("not found");
        storage.Verify(s => s.DownloadAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private static VelocityCredit.Domain.Entities.Lending.Document BuildDocument(
        string contentType = "image/jpeg") => new()
    {
        Id = Guid.NewGuid(),
        OwnerId = Guid.NewGuid(),
        OwnerType = DocumentOwnerType.Borrower,
        DocumentType = DocumentType.PanCard,
        FileName = "pan.jpg",
        StoredFileName = "abc.jpg",
        ContentType = contentType,
        FileSizeBytes = 1024,
        StoragePath = "2026/01/abc.jpg",
        CreatedAtUtc = DateTime.UtcNow,
    };

    private static Mock<IUnitOfWork> BuildUnitOfWorkReturning(
        VelocityCredit.Domain.Entities.Lending.Document doc)
    {
        var uow = new Mock<IUnitOfWork>();
        var docRepo = new Mock<IDocumentRepository>();
        docRepo.Setup(r => r.GetByIdAsync(doc.Id, It.IsAny<CancellationToken>()))
               .ReturnsAsync(doc);
        uow.Setup(u => u.Documents).Returns(docRepo.Object);
        return uow;
    }
}
