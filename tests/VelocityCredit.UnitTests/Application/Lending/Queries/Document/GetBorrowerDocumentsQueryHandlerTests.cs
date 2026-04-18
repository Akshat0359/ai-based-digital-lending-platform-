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
/// Tests for <see cref="GetBorrowerDocumentsQueryHandler"/> — verifies admin
/// KYC document listing is scoped to <see cref="DocumentOwnerType.Borrower"/>
/// and ordered newest-first.
/// </summary>
[Trait("Category", "Unit")]
[Trait("Feature", "Lending")]
public class GetBorrowerDocumentsQueryHandlerTests
{
    [Fact]
    public async Task Handle_WithEmptyBorrowerId_ReturnsFailure()
    {
        var handler = new GetBorrowerDocumentsQueryHandler(
            new Mock<IUnitOfWork>().Object,
            new Mock<ILogger<GetBorrowerDocumentsQueryHandler>>().Object);

        var result = await handler.Handle(
            new GetBorrowerDocumentsQuery(Guid.Empty), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("required");
    }

    [Fact]
    public async Task Handle_ReturnsDocumentsOrderedNewestFirst()
    {
        var borrowerId = Guid.NewGuid();
        var older = BuildDocument(borrowerId, DateTime.UtcNow.AddDays(-2));
        var newer = BuildDocument(borrowerId, DateTime.UtcNow);

        var docRepo = new Mock<IDocumentRepository>();
        docRepo.Setup(r => r.GetByOwnerAsync(
                    borrowerId, DocumentOwnerType.Borrower, It.IsAny<CancellationToken>()))
               .ReturnsAsync([older, newer]);

        var uow = new Mock<IUnitOfWork>();
        uow.Setup(u => u.Documents).Returns(docRepo.Object);

        var handler = new GetBorrowerDocumentsQueryHandler(
            uow.Object, new Mock<ILogger<GetBorrowerDocumentsQueryHandler>>().Object);

        var result = await handler.Handle(
            new GetBorrowerDocumentsQuery(borrowerId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().HaveCount(2);
        result.Value![0].Id.Should().Be(newer.Id);
        result.Value[1].Id.Should().Be(older.Id);
    }

    [Fact]
    public async Task Handle_AlwaysQueriesForBorrowerOwnerType()
    {
        var borrowerId = Guid.NewGuid();
        var docRepo = new Mock<IDocumentRepository>();
        docRepo.Setup(r => r.GetByOwnerAsync(
                    It.IsAny<Guid>(), It.IsAny<DocumentOwnerType>(), It.IsAny<CancellationToken>()))
               .ReturnsAsync([]);

        var uow = new Mock<IUnitOfWork>();
        uow.Setup(u => u.Documents).Returns(docRepo.Object);

        var handler = new GetBorrowerDocumentsQueryHandler(
            uow.Object, new Mock<ILogger<GetBorrowerDocumentsQueryHandler>>().Object);

        await handler.Handle(new GetBorrowerDocumentsQuery(borrowerId), CancellationToken.None);

        docRepo.Verify(r => r.GetByOwnerAsync(
            borrowerId, DocumentOwnerType.Borrower, It.IsAny<CancellationToken>()), Times.Once);
        docRepo.Verify(r => r.GetByOwnerAsync(
            It.IsAny<Guid>(), DocumentOwnerType.LoanApplication, It.IsAny<CancellationToken>()), Times.Never);
    }

    private static VelocityCredit.Domain.Entities.Lending.Document BuildDocument(
        Guid borrowerId, DateTime createdAt) => new()
    {
        Id = Guid.NewGuid(),
        OwnerId = borrowerId,
        OwnerType = DocumentOwnerType.Borrower,
        DocumentType = DocumentType.Aadhaar,
        FileName = "aadhaar.pdf",
        StoredFileName = Guid.NewGuid() + ".pdf",
        ContentType = "application/pdf",
        FileSizeBytes = 512,
        StoragePath = $"2026/01/{Guid.NewGuid()}.pdf",
        CreatedAtUtc = createdAt,
    };
}
