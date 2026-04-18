using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Repositories.Lending;
using VelocityCredit.Application.Lending.Queries.Document;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Enums;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Lending.Queries.Document;

/// <summary>
/// Tests for <see cref="GetMyDocumentContentQueryHandler"/> — the borrower-self
/// download handler. Critical: verifies that one borrower cannot download
/// another borrower's document.
/// </summary>
[Trait("Category", "Unit")]
[Trait("Feature", "Lending")]
public class GetMyDocumentContentQueryHandlerTests
{
    [Fact]
    public async Task Handle_WhenNotAuthenticated_Throws()
    {
        var (handler, _, _) = BuildHandler(authenticated: false);

        var act = () => handler.Handle(
            new GetMyDocumentContentQuery(Guid.NewGuid()), CancellationToken.None);

        await act.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task Handle_WhenDocumentBelongsToBorrower_Succeeds()
    {
        var userId = Guid.NewGuid();
        var borrower = new Borrower { Id = Guid.NewGuid(), UserId = userId };
        var doc = BuildDocument(ownerId: borrower.Id, ownerType: DocumentOwnerType.Borrower);

        var (handler, storage, _) = BuildHandler(
            authenticated: true, userId: userId, borrower: borrower, document: doc,
            fileExists: true);

        var result = await handler.Handle(
            new GetMyDocumentContentQuery(doc.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        storage.Verify(s => s.DownloadAsync(doc.StoragePath, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenDocumentOwnedByDifferentBorrower_ReturnsNotFound()
    {
        var userId = Guid.NewGuid();
        var borrower = new Borrower { Id = Guid.NewGuid(), UserId = userId };
        var otherBorrowerId = Guid.NewGuid();
        var doc = BuildDocument(ownerId: otherBorrowerId, ownerType: DocumentOwnerType.Borrower);

        var (handler, storage, _) = BuildHandler(
            authenticated: true, userId: userId, borrower: borrower, document: doc,
            fileExists: true);

        var result = await handler.Handle(
            new GetMyDocumentContentQuery(doc.Id), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("not found"); // Masked as not-found to avoid leaks
        storage.Verify(s => s.DownloadAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenLoanApplicationDocumentOwnedByUser_Succeeds()
    {
        var userId = Guid.NewGuid();
        var borrower = new Borrower { Id = Guid.NewGuid(), UserId = userId };
        var applicationId = Guid.NewGuid();
        var application = new LoanApplication { Id = applicationId, BorrowerId = borrower.Id };
        var doc = BuildDocument(ownerId: applicationId, ownerType: DocumentOwnerType.LoanApplication);

        var (handler, _, uow) = BuildHandler(
            authenticated: true, userId: userId, borrower: borrower, document: doc,
            fileExists: true);

        var appRepo = new Mock<ILoanApplicationRepository>();
        appRepo.Setup(r => r.GetByIdAsync(applicationId, It.IsAny<CancellationToken>()))
               .ReturnsAsync(application);
        uow.Setup(u => u.LoanApplications).Returns(appRepo.Object);

        var result = await handler.Handle(
            new GetMyDocumentContentQuery(doc.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_WhenLoanApplicationBelongsToAnotherBorrower_ReturnsNotFound()
    {
        var userId = Guid.NewGuid();
        var borrower = new Borrower { Id = Guid.NewGuid(), UserId = userId };
        var applicationId = Guid.NewGuid();
        var application = new LoanApplication { Id = applicationId, BorrowerId = Guid.NewGuid() };
        var doc = BuildDocument(ownerId: applicationId, ownerType: DocumentOwnerType.LoanApplication);

        var (handler, storage, uow) = BuildHandler(
            authenticated: true, userId: userId, borrower: borrower, document: doc,
            fileExists: true);

        var appRepo = new Mock<ILoanApplicationRepository>();
        appRepo.Setup(r => r.GetByIdAsync(applicationId, It.IsAny<CancellationToken>()))
               .ReturnsAsync(application);
        uow.Setup(u => u.LoanApplications).Returns(appRepo.Object);

        var result = await handler.Handle(
            new GetMyDocumentContentQuery(doc.Id), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        storage.Verify(s => s.DownloadAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenUserHasNoBorrowerProfile_ReturnsNotFound()
    {
        var userId = Guid.NewGuid();
        var doc = BuildDocument(ownerId: Guid.NewGuid(), ownerType: DocumentOwnerType.Borrower);

        var (handler, storage, _) = BuildHandler(
            authenticated: true, userId: userId, borrower: null, document: doc,
            fileExists: true);

        var result = await handler.Handle(
            new GetMyDocumentContentQuery(doc.Id), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        storage.Verify(s => s.DownloadAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static (GetMyDocumentContentQueryHandler Handler, Mock<IDocumentStorageService> Storage, Mock<IUnitOfWork> UnitOfWork)
        BuildHandler(
            bool authenticated,
            Guid? userId = null,
            Borrower? borrower = null,
            VelocityCredit.Domain.Entities.Lending.Document? document = null,
            bool fileExists = true)
    {
        var uow = new Mock<IUnitOfWork>();

        var docRepo = new Mock<IDocumentRepository>();
        docRepo.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
               .ReturnsAsync(document);
        uow.Setup(u => u.Documents).Returns(docRepo.Object);

        var borrowerRepo = new Mock<IBorrowerRepository>();
        borrowerRepo.Setup(r => r.GetByUserIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(borrower);
        uow.Setup(u => u.Borrowers).Returns(borrowerRepo.Object);

        var storage = new Mock<IDocumentStorageService>();
        storage.Setup(s => s.ExistsAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
               .ReturnsAsync(fileExists);
        storage.Setup(s => s.DownloadAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
               .ReturnsAsync(new MemoryStream([1, 2]));

        var currentUser = new Mock<ICurrentUser>();
        currentUser.Setup(c => c.UserId).Returns(authenticated ? (userId ?? Guid.NewGuid()).ToString() : null);
        currentUser.Setup(c => c.IsAuthenticated).Returns(authenticated);

        var handler = new GetMyDocumentContentQueryHandler(
            uow.Object,
            storage.Object,
            currentUser.Object,
            new Mock<ILogger<GetMyDocumentContentQueryHandler>>().Object);

        return (handler, storage, uow);
    }

    private static VelocityCredit.Domain.Entities.Lending.Document BuildDocument(
        Guid ownerId, DocumentOwnerType ownerType) => new()
    {
        Id = Guid.NewGuid(),
        OwnerId = ownerId,
        OwnerType = ownerType,
        DocumentType = DocumentType.PanCard,
        FileName = "pan.jpg",
        StoredFileName = "abc.jpg",
        ContentType = "image/jpeg",
        FileSizeBytes = 1024,
        StoragePath = "2026/01/abc.jpg",
        CreatedAtUtc = DateTime.UtcNow,
    };
}
