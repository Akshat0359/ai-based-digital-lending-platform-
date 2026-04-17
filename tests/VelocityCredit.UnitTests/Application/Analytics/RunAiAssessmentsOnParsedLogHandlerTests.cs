using FluentAssertions;
using MediatR;
using Microsoft.Extensions.Logging;
using Moq;
using VelocityCredit.Application.AI.Commands.DetectAnomalies;
using VelocityCredit.Application.AI.Queries.GetFinancialHealth;
using VelocityCredit.Application.Analytics.Events;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.AI;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Analytics;

[Trait("Category", "Unit")]
[Trait("Feature", "Analytics")]
public class RunAiAssessmentsOnParsedLogHandlerTests
{
    [Fact]
    public async Task Handle_WhenBorrowerLinked_DispatchesDetectAnomaliesAndGetFinancialHealth()
    {
        var mediator = new Mock<IMediator>();
        mediator
            .Setup(m => m.Send(It.IsAny<DetectAnomaliesCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<AnomalyDetectionResponseDto>.Success(new AnomalyDetectionResponseDto()));
        mediator
            .Setup(m => m.Send(It.IsAny<GetFinancialHealthQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<FinancialHealthResponseDto>.Success(new FinancialHealthResponseDto()));

        var sut = new RunAiAssessmentsOnParsedLogHandler(
            mediator.Object,
            Mock.Of<ILogger<RunAiAssessmentsOnParsedLogHandler>>());

        var borrowerId = Guid.NewGuid();
        var evt = new TransactionLogParsedEvent(
            TransactionLogId: Guid.NewGuid(),
            UserId: Guid.NewGuid(),
            BorrowerId: borrowerId,
            RecordCount: 25,
            FinancialStatementId: Guid.NewGuid());

        await sut.Handle(evt, CancellationToken.None);

        mediator.Verify(
            m => m.Send(
                It.Is<DetectAnomaliesCommand>(c => c.BorrowerId == borrowerId && c.TransactionLogId == evt.TransactionLogId),
                It.IsAny<CancellationToken>()),
            Times.Once);
        mediator.Verify(
            m => m.Send(
                It.Is<GetFinancialHealthQuery>(q => q.BorrowerId == borrowerId),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Handle_WhenNoBorrowerLinked_SkipsDownstreamDispatch()
    {
        var mediator = new Mock<IMediator>();

        var sut = new RunAiAssessmentsOnParsedLogHandler(
            mediator.Object,
            Mock.Of<ILogger<RunAiAssessmentsOnParsedLogHandler>>());

        var evt = new TransactionLogParsedEvent(
            TransactionLogId: Guid.NewGuid(),
            UserId: Guid.NewGuid(),
            BorrowerId: null,
            RecordCount: 10,
            FinancialStatementId: null);

        await sut.Handle(evt, CancellationToken.None);

        mediator.Verify(
            m => m.Send(It.IsAny<IRequest<Result<AnomalyDetectionResponseDto>>>(), It.IsAny<CancellationToken>()),
            Times.Never);
        mediator.Verify(
            m => m.Send(It.IsAny<IRequest<Result<FinancialHealthResponseDto>>>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Handle_WhenRecordCountZero_SkipsDownstreamDispatch()
    {
        var mediator = new Mock<IMediator>();
        var sut = new RunAiAssessmentsOnParsedLogHandler(
            mediator.Object,
            Mock.Of<ILogger<RunAiAssessmentsOnParsedLogHandler>>());

        var evt = new TransactionLogParsedEvent(
            TransactionLogId: Guid.NewGuid(),
            UserId: Guid.NewGuid(),
            BorrowerId: Guid.NewGuid(),
            RecordCount: 0,
            FinancialStatementId: null);

        await sut.Handle(evt, CancellationToken.None);

        mediator.Verify(
            m => m.Send(It.IsAny<DetectAnomaliesCommand>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Handle_WhenDownstreamThrows_DoesNotPropagateException()
    {
        var mediator = new Mock<IMediator>();
        mediator
            .Setup(m => m.Send(It.IsAny<DetectAnomaliesCommand>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("boom"));
        mediator
            .Setup(m => m.Send(It.IsAny<GetFinancialHealthQuery>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("boom2"));

        var sut = new RunAiAssessmentsOnParsedLogHandler(
            mediator.Object,
            Mock.Of<ILogger<RunAiAssessmentsOnParsedLogHandler>>());

        var evt = new TransactionLogParsedEvent(
            TransactionLogId: Guid.NewGuid(),
            UserId: Guid.NewGuid(),
            BorrowerId: Guid.NewGuid(),
            RecordCount: 5,
            FinancialStatementId: null);

        var act = async () => await sut.Handle(evt, CancellationToken.None);
        await act.Should().NotThrowAsync();
    }
}
