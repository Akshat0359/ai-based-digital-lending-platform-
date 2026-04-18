using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Repositories.Lending;
using VelocityCredit.Application.Lending.Commands.Borrower;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Enums;
using VelocityCredit.UnitTests.TestHelpers.Builders;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Lending.Commands.BorrowerHandlers;

/// <summary>
/// Tests for <see cref="SubmitKycCommandHandler"/>. The critical regression
/// covered here is that the handler must persist the KYC status transition —
/// <c>GetByUserIdAsync</c> returns the borrower with <c>AsNoTracking()</c>, so
/// the handler must explicitly call <c>UpdateAsync</c> before <c>SaveChangesAsync</c>
/// or the new <c>KycStatus = Submitted</c> is silently dropped on save.
/// </summary>
[Trait("Category", "Unit")]
[Trait("Feature", "Lending")]
public class SubmitKycCommandHandlerTests
{
    private static SubmitKycCommandHandler BuildHandler(
        Mock<IUnitOfWork> uow,
        Guid userId)
    {
        var currentUser = new Mock<ICurrentUser>();
        currentUser.Setup(u => u.UserId).Returns(userId.ToString());
        currentUser.Setup(u => u.IsAuthenticated).Returns(true);

        return new SubmitKycCommandHandler(
            uow.Object,
            currentUser.Object,
            new Mock<ILogger<SubmitKycCommandHandler>>().Object);
    }

    [Fact]
    public async Task Handle_PendingBorrower_PersistsStatusTransitionViaUpdateAsync()
    {
        // Arrange — borrower returned from AsNoTracking repository.
        var userId = Guid.NewGuid();
        var borrower = new BorrowerBuilder()
            .WithUserId(userId)
            .WithKycStatus(KycStatus.Pending)
            .Build();

        var borrowerRepo = new Mock<IBorrowerRepository>();
        borrowerRepo.Setup(r => r.GetByUserIdAsync(userId, It.IsAny<CancellationToken>()))
                    .ReturnsAsync(borrower);

        var uow = new Mock<IUnitOfWork>();
        uow.Setup(u => u.Borrowers).Returns(borrowerRepo.Object);

        // Act
        var result = await BuildHandler(uow, userId)
            .Handle(new SubmitKycCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.KycStatus.Should().Be(KycStatus.Submitted);

        // Regression: without UpdateAsync the AsNoTracking borrower is never
        // attached to the change tracker and SaveChangesAsync is a no-op.
        borrowerRepo.Verify(r => r.UpdateAsync(
            borrower, borrower.RowVersion, It.IsAny<CancellationToken>()), Times.Once);
        uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_RejectedBorrower_AllowsResubmissionAndPersists()
    {
        var userId = Guid.NewGuid();
        var borrower = new BorrowerBuilder()
            .WithUserId(userId)
            .WithKycStatus(KycStatus.Rejected)
            .Build();

        var borrowerRepo = new Mock<IBorrowerRepository>();
        borrowerRepo.Setup(r => r.GetByUserIdAsync(userId, It.IsAny<CancellationToken>()))
                    .ReturnsAsync(borrower);
        var uow = new Mock<IUnitOfWork>();
        uow.Setup(u => u.Borrowers).Returns(borrowerRepo.Object);

        var result = await BuildHandler(uow, userId)
            .Handle(new SubmitKycCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value!.KycStatus.Should().Be(KycStatus.Submitted);
        borrowerRepo.Verify(r => r.UpdateAsync(
            borrower, It.IsAny<byte[]>(), It.IsAny<CancellationToken>()), Times.Once);
        uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_BorrowerAlreadySubmitted_ReturnsFailureWithoutPersisting()
    {
        var userId = Guid.NewGuid();
        var borrower = new BorrowerBuilder()
            .WithUserId(userId)
            .WithKycStatus(KycStatus.Submitted)
            .Build();

        var borrowerRepo = new Mock<IBorrowerRepository>();
        borrowerRepo.Setup(r => r.GetByUserIdAsync(userId, It.IsAny<CancellationToken>()))
                    .ReturnsAsync(borrower);
        var uow = new Mock<IUnitOfWork>();
        uow.Setup(u => u.Borrowers).Returns(borrowerRepo.Object);

        var result = await BuildHandler(uow, userId)
            .Handle(new SubmitKycCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("Cannot submit KYC");
        borrowerRepo.Verify(r => r.UpdateAsync(
            It.IsAny<global::VelocityCredit.Domain.Entities.Lending.Borrower>(),
            It.IsAny<byte[]>(),
            It.IsAny<CancellationToken>()), Times.Never);
        uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_BorrowerNotFound_ReturnsFailure()
    {
        var userId = Guid.NewGuid();
        var borrowerRepo = new Mock<IBorrowerRepository>();
        borrowerRepo.Setup(r => r.GetByUserIdAsync(userId, It.IsAny<CancellationToken>()))
                    .ReturnsAsync((global::VelocityCredit.Domain.Entities.Lending.Borrower?)null);
        var uow = new Mock<IUnitOfWork>();
        uow.Setup(u => u.Borrowers).Returns(borrowerRepo.Object);

        var result = await BuildHandler(uow, userId)
            .Handle(new SubmitKycCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("Borrower profile not found");
        uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }
}
