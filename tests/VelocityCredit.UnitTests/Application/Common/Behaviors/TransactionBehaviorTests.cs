using FluentAssertions;
using MediatR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common.Behaviors;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Common.Behaviors;

[Trait("Category", "Unit")]
[Trait("Feature", "Behaviors")]
public class TransactionBehaviorTests
{
    private readonly Mock<IUnitOfWork> _unitOfWorkMock = new();

    // ── Non-transactional command passthrough ─────────────────────────────────

    [Fact]
    public async Task Handle_NonTransactionalCommand_DoesNotStartTransaction()
    {
        var behavior = new TransactionBehavior<TestNonTransactionalCommand, string>(
            _unitOfWorkMock.Object,
            NullLogger<TransactionBehavior<TestNonTransactionalCommand, string>>.Instance);

        var result = await behavior.Handle(
            new TestNonTransactionalCommand(),
            (ct) => Task.FromResult("ok"),
            CancellationToken.None);

        result.Should().Be("ok");
        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // ── Transactional command — success ───────────────────────────────────────

    [Fact]
    public async Task Handle_TransactionalCommand_BeginsAndCommitsTransaction()
    {
        var behavior = new TransactionBehavior<TestTransactionalCommand, string>(
            _unitOfWorkMock.Object,
            NullLogger<TransactionBehavior<TestTransactionalCommand, string>>.Instance);

        var result = await behavior.Handle(
            new TestTransactionalCommand(),
            (ct) => Task.FromResult("committed"),
            CancellationToken.None);

        result.Should().Be("committed");
        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // ── Transactional command — failure ───────────────────────────────────────

    [Fact]
    public async Task Handle_TransactionalCommand_OnException_RollsBack()
    {
        var behavior = new TransactionBehavior<TestTransactionalCommand, string>(
            _unitOfWorkMock.Object,
            NullLogger<TransactionBehavior<TestTransactionalCommand, string>>.Instance);

        var act = () => behavior.Handle(
            new TestTransactionalCommand(),
            (ct) => throw new InvalidOperationException("handler failed"),
            CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // ── Test command types ────────────────────────────────────────────────────

    private record TestNonTransactionalCommand : IRequest<string>;

    private record TestTransactionalCommand : IRequest<string>, ITransactionalCommand;
}
