using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Repositories.Admin;
using VelocityCredit.Application.Admin.Commands.Reconciliation;
using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.Enums;
using VelocityCredit.UnitTests.TestHelpers.Fixtures;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Admin.Commands.Reconciliation;

[Trait("Category", "Unit")]
[Trait("Feature", "Reconciliation")]
public class ResolveReconciliationItemCommandHandlerTests
{
    private static ReconciliationItem CreatePendingItem()
    {
        return ReconciliationItem.CreateMatched(
            reportId: Guid.NewGuid(),
            paymentId: Guid.NewGuid(),
            razorpayPaymentId: "pay_abc",
            settlementId: "setl_1",
            dbAmount: 100.00m,
            razorpayAmount: 120.00m, // >1 diff → AmountMismatch, Resolution still Pending
            fee: 2.0m,
            tax: 0.5m,
            paymentNumber: "PAY-001",
            loanNumber: null,
            borrowerName: null);
    }

    private static (ResolveReconciliationItemCommandHandler sut,
                    CommandHandlerTestFixture<ResolveReconciliationItemCommandHandler> fx,
                    Mock<IReconciliationItemRepository> repo)
        BuildSut(ReconciliationItem? item, Guid adminId)
    {
        var fx = new CommandHandlerTestFixture<ResolveReconciliationItemCommandHandler>()
            .WithAuthenticatedUser(adminId);

        var repo = new Mock<IReconciliationItemRepository>();
        repo.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(item);
        repo.Setup(r => r.UpdateAsync(It.IsAny<ReconciliationItem>(), It.IsAny<byte[]>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        fx.MockUnitOfWork.Setup(u => u.ReconciliationItems).Returns(repo.Object);
        fx.MockUnitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var sut = new ResolveReconciliationItemCommandHandler(
            fx.MockUnitOfWork.Object,
            fx.MockCurrentUser.Object,
            NullLogger<ResolveReconciliationItemCommandHandler>.Instance);

        return (sut, fx, repo);
    }

    [Fact]
    public async Task Handle_EmptyItemId_ReturnsFailure()
    {
        var (sut, _, _) = BuildSut(item: null, adminId: Guid.NewGuid());

        var result = await sut.Handle(
            new ResolveReconciliationItemCommand(Guid.Empty, ReconciliationResolution.Ignored, "n/a"),
            CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("ItemId");
    }

    [Fact]
    public async Task Handle_UnauthenticatedUser_ReturnsFailure()
    {
        var fx = new CommandHandlerTestFixture<ResolveReconciliationItemCommandHandler>()
            .WithUnauthenticatedUser();
        var sut = new ResolveReconciliationItemCommandHandler(
            fx.MockUnitOfWork.Object,
            fx.MockCurrentUser.Object,
            NullLogger<ResolveReconciliationItemCommandHandler>.Instance);

        var result = await sut.Handle(
            new ResolveReconciliationItemCommand(Guid.NewGuid(), ReconciliationResolution.Ignored, "n/a"),
            CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("admin");
    }

    [Fact]
    public async Task Handle_InvalidUserIdFormat_ReturnsFailure()
    {
        var fx = new CommandHandlerTestFixture<ResolveReconciliationItemCommandHandler>()
            .WithInvalidUserIdFormat();
        var sut = new ResolveReconciliationItemCommandHandler(
            fx.MockUnitOfWork.Object,
            fx.MockCurrentUser.Object,
            NullLogger<ResolveReconciliationItemCommandHandler>.Instance);

        var result = await sut.Handle(
            new ResolveReconciliationItemCommand(Guid.NewGuid(), ReconciliationResolution.Ignored, "n/a"),
            CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_ItemNotFound_ReturnsFailure()
    {
        var (sut, _, _) = BuildSut(item: null, adminId: Guid.NewGuid());

        var result = await sut.Handle(
            new ResolveReconciliationItemCommand(Guid.NewGuid(), ReconciliationResolution.Ignored, "valid note"),
            CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("not found");
    }

    [Fact]
    public async Task Handle_ValidResolution_PersistsAndReturnsSuccess()
    {
        var item = CreatePendingItem();
        var adminId = Guid.NewGuid();
        var (sut, fx, repo) = BuildSut(item, adminId);

        var result = await sut.Handle(
            new ResolveReconciliationItemCommand(
                item.Id, ReconciliationResolution.Ignored, "mismatch is expected — bank holiday"),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value!.Id.Should().Be(item.Id);
        result.Value!.Resolution.Should().Be(ReconciliationResolution.Ignored);
        result.Value!.ResolvedBy.Should().Be(adminId.ToString());

        item.Resolution.Should().Be(ReconciliationResolution.Ignored);
        item.ResolvedBy.Should().Be(adminId);

        repo.Verify(r => r.UpdateAsync(item, It.IsAny<byte[]>(), It.IsAny<CancellationToken>()), Times.Once);
        fx.MockUnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_PendingResolution_ReturnsFailure()
    {
        var item = CreatePendingItem();
        var (sut, _, _) = BuildSut(item, adminId: Guid.NewGuid());

        var result = await sut.Handle(
            new ResolveReconciliationItemCommand(
                item.Id, ReconciliationResolution.Pending, "notes"),
            CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        // Surfaces the domain ArgumentException message.
        result.Error.Should().Contain("Pending");
    }

    [Fact]
    public async Task Handle_ResolveTwice_SecondCallFails()
    {
        var item = CreatePendingItem();
        var adminId = Guid.NewGuid();
        var (sut, _, _) = BuildSut(item, adminId);

        var first = await sut.Handle(
            new ResolveReconciliationItemCommand(
                item.Id, ReconciliationResolution.ManuallyVerified, null),
            CancellationToken.None);
        first.IsSuccess.Should().BeTrue();

        var second = await sut.Handle(
            new ResolveReconciliationItemCommand(
                item.Id, ReconciliationResolution.Ignored, "try again"),
            CancellationToken.None);

        second.IsSuccess.Should().BeFalse();
        second.Error.Should().Contain("already resolved");
    }
}
