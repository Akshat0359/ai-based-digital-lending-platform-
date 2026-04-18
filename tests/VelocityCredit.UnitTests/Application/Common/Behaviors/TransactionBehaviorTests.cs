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

    public TransactionBehaviorTests()
    {
        // TransactionBehavior now runs its begin/next/commit flow through
        // IUnitOfWork.ExecuteWithRetryAsync so it plays nicely with
        // SqlServerRetryingExecutionStrategy. The mock must therefore actually
        // invoke the operation it's given.
        _unitOfWorkMock
            .Setup(u => u.ExecuteWithRetryAsync(
                It.IsAny<Func<Task<string>>>(),
                It.IsAny<CancellationToken>()))
            .Returns((Func<Task<string>> op, CancellationToken _) => op());
    }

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

    // ── BeginTransaction failure — does NOT attempt rollback ──────────────────

    [Fact]
    public async Task Handle_BeginTransactionFails_DoesNotRollback()
    {
        _unitOfWorkMock
            .Setup(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("A transaction is already in progress"));

        var behavior = new TransactionBehavior<TestTransactionalCommand, string>(
            _unitOfWorkMock.Object,
            NullLogger<TransactionBehavior<TestTransactionalCommand, string>>.Instance);

        var act = () => behavior.Handle(
            new TestTransactionalCommand(),
            (ct) => Task.FromResult("should-not-reach"),
            CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("A transaction is already in progress");

        // Rollback must NOT be called — we didn't start the transaction
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // ── Rollback failure is swallowed, original exception propagates ──────────

    [Fact]
    public async Task Handle_RollbackAlsoFails_OriginalExceptionPropagates()
    {
        _unitOfWorkMock
            .Setup(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("rollback failed"));

        var behavior = new TransactionBehavior<TestTransactionalCommand, string>(
            _unitOfWorkMock.Object,
            NullLogger<TransactionBehavior<TestTransactionalCommand, string>>.Instance);

        var act = () => behavior.Handle(
            new TestTransactionalCommand(),
            (ct) => throw new InvalidOperationException("handler failed"),
            CancellationToken.None);

        // The original "handler failed" exception should propagate, not "rollback failed"
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("handler failed");
    }

    // ── Test command types ────────────────────────────────────────────────────

    private record TestNonTransactionalCommand : IRequest<string>;

    private record TestTransactionalCommand : IRequest<string>, ITransactionalCommand;
}
