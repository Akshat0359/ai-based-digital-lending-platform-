using FluentAssertions;
using MediatR;
using Microsoft.Extensions.Logging;
using Moq;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Repositories.Lending;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Lending.Queries.Document;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Enums;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Lending.Queries.Document;

/// <summary>
/// Tests for <see cref="GetAdminLoanDocumentContentQueryHandler"/> — verifies
/// that loan-scoped admin downloads resolve the loan's originating application
/// and forward the scope onto the shared admin document content handler.
/// </summary>
[Trait("Category", "Unit")]
[Trait("Feature", "Lending")]
public class GetAdminLoanDocumentContentQueryHandlerTests
{
    [Fact]
    public async Task Handle_WhenLoanNotFound_ReturnsNotFound()
    {
        var uow = new Mock<IUnitOfWork>();
        var loanRepo = new Mock<ILoanRepository>();
        loanRepo.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((Loan?)null);
        uow.Setup(u => u.Loans).Returns(loanRepo.Object);

        var mediator = new Mock<IMediator>();

        var handler = new GetAdminLoanDocumentContentQueryHandler(
            uow.Object, mediator.Object,
            new Mock<ILogger<GetAdminLoanDocumentContentQueryHandler>>().Object);

        var result = await handler.Handle(
            new GetAdminLoanDocumentContentQuery(Guid.NewGuid(), Guid.NewGuid()),
            CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("not found");
        mediator.Verify(m => m.Send(
            It.IsAny<GetAdminDocumentContentQuery>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Handle_WhenLoanExists_ForwardsApplicationIdAsExpectedOwner()
    {
        var loanId = Guid.NewGuid();
        var applicationId = Guid.NewGuid();
        var documentId = Guid.NewGuid();
        var loan = new Loan { Id = loanId, ApplicationId = applicationId };

        var uow = new Mock<IUnitOfWork>();
        var loanRepo = new Mock<ILoanRepository>();
        loanRepo.Setup(r => r.GetByIdAsync(loanId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(loan);
        uow.Setup(u => u.Loans).Returns(loanRepo.Object);

        GetAdminDocumentContentQuery? capturedInnerQuery = null;
        var mediator = new Mock<IMediator>();
        mediator.Setup(m => m.Send(
                    It.IsAny<GetAdminDocumentContentQuery>(), It.IsAny<CancellationToken>()))
                .Callback<IRequest<Result<DocumentContentResult>>, CancellationToken>(
                    (q, _) => capturedInnerQuery = (GetAdminDocumentContentQuery)q)
                .ReturnsAsync(Result<DocumentContentResult>.Success(new DocumentContentResult
                {
                    Content = new MemoryStream(),
                    FileName = "x",
                    ContentType = "application/pdf",
                    FileSizeBytes = 0,
                }));

        var handler = new GetAdminLoanDocumentContentQueryHandler(
            uow.Object, mediator.Object,
            new Mock<ILogger<GetAdminLoanDocumentContentQueryHandler>>().Object);

        var result = await handler.Handle(
            new GetAdminLoanDocumentContentQuery(loanId, documentId),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        capturedInnerQuery.Should().NotBeNull();
        capturedInnerQuery!.DocumentId.Should().Be(documentId);
        capturedInnerQuery.ExpectedOwnerType.Should().Be(DocumentOwnerType.LoanApplication);
        capturedInnerQuery.ExpectedOwnerId.Should().Be(applicationId);
    }
}
