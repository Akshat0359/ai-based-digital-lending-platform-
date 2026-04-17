using FluentAssertions;
using MediatR;
using Microsoft.Extensions.Logging;
using Moq;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.AI;
using VelocityCredit.Application.Abstractions.Repositories.Analytics;
using VelocityCredit.Application.Abstractions.Repositories.Lending;
using VelocityCredit.Application.Analytics;
using VelocityCredit.Application.Analytics.Commands;
using VelocityCredit.Application.Analytics.Events;
using VelocityCredit.Application.Analytics.Handlers;
using VelocityCredit.Domain.Entities.Analytics;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Enums;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Analytics;

[Trait("Category", "Unit")]
[Trait("Feature", "Analytics")]
public class UploadTransactionLogCommandHandlerTests
{
    [Fact]
    public async Task Handle_WhenGptUnavailable_FallsBackAndPersistsParsedLogAndStatement()
    {
        // Arrange: create deterministic input with recurring rent and salary rows.
        var userId = Guid.NewGuid();
        var csvRows = new List<RawTransactionRow>
        {
            new(new DateOnly(2026, 01, 05), "SALARY CREDIT", 80_000m, TransactionType.Credit, 80_000m, 2),
            new(new DateOnly(2026, 01, 08), "HOUSE RENT", 20_000m, TransactionType.Debit, 60_000m, 3),
            new(new DateOnly(2026, 02, 08), "HOUSE RENT", 20_000m, TransactionType.Debit, 40_000m, 4),
            new(new DateOnly(2026, 03, 08), "HOUSE RENT", 20_000m, TransactionType.Debit, 20_000m, 5),
        };

        var parseResult = new ParseResult(csvRows, [], "HDFC Bank", null);
        var parser = new Mock<ITransactionParser>();
        parser.Setup(p => p.CanParse(It.IsAny<string>(), It.IsAny<string>())).Returns(true);
        parser.Setup(p => p.ParseAsync(It.IsAny<Stream>(), It.IsAny<CancellationToken>())).ReturnsAsync(parseResult);

        var transactionLogRepo = new Mock<ITransactionLogRepository>();
        var transactionRecordRepo = new Mock<ITransactionRecordRepository>();
        var statementRepo = new Mock<IFinancialStatementRepository>();
        var borrowerRepo = new Mock<IBorrowerRepository>();

        transactionLogRepo
            .Setup(x => x.AddAsync(It.IsAny<TransactionLog>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((TransactionLog log, CancellationToken _) => log);

        borrowerRepo
            .Setup(x => x.GetByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Borrower { Id = Guid.NewGuid(), UserId = userId });

        var unitOfWork = new Mock<IUnitOfWork>();
        unitOfWork.SetupGet(x => x.TransactionLogs).Returns(transactionLogRepo.Object);
        unitOfWork.SetupGet(x => x.TransactionRecords).Returns(transactionRecordRepo.Object);
        unitOfWork.SetupGet(x => x.FinancialStatements).Returns(statementRepo.Object);
        unitOfWork.SetupGet(x => x.Borrowers).Returns(borrowerRepo.Object);
        unitOfWork.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var currentUser = new Mock<ICurrentUser>();
        currentUser.SetupGet(x => x.UserId).Returns(userId.ToString());

        var categorizationAi = new Mock<ITransactionCategorizationAiService>();
        categorizationAi
            .Setup(x => x.CategorizeAsync(It.IsAny<IReadOnlyList<TransactionDescriptionInput>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<GptCategorizationResult>?)null);

        var sut = new UploadTransactionLogCommandHandler(
            unitOfWork.Object,
            new TransactionParserResolver([parser.Object]),
            new TransactionCategorizationEngine(),
            new RecurrenceDetector(),
            categorizationAi.Object,
            Mock.Of<IPublisher>(),
            currentUser.Object,
            Mock.Of<ILogger<UploadTransactionLogCommandHandler>>());

        var command = new UploadTransactionLogCommand(
            "statement.csv",
            200,
            "text/csv",
            new MemoryStream(new byte[] { 1, 2, 3 }),
            "HDFC");

        // Act
        var result = await sut.Handle(command, CancellationToken.None);

        // Assert: pipeline succeeds and repositories receive parsed entities.
        result.IsSuccess.Should().BeTrue();
        result.Value!.ParseStatus.Should().Be(ParseStatus.Parsed);
        result.Value.RecordCount.Should().Be(csvRows.Count);

        transactionRecordRepo.Verify(
            x => x.AddRangeAsync(
                It.Is<IEnumerable<TransactionRecord>>(records => records.Count() == csvRows.Count),
                It.IsAny<CancellationToken>()),
            Times.Once);

        statementRepo.Verify(
            x => x.AddAsync(
                It.Is<FinancialStatement>(s =>
                    s.TotalIncome == 80_000m &&
                    s.TotalExpenses == 60_000m &&
                    s.NetSavings == 20_000m),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Handle_WhenParserReturnsMixedRows_MarksLogAsPartiallyParsed()
    {
        // Arrange: include parse error while still producing valid rows.
        var userId = Guid.NewGuid();
        var parseResult = new ParseResult(
            [new RawTransactionRow(new DateOnly(2026, 03, 01), "SALARY", 50_000m, TransactionType.Credit, 50_000m, 2)],
            [new ParseError(3, "Amount", "Invalid number")],
            "SBI",
            null);

        var parser = new Mock<ITransactionParser>();
        parser.Setup(p => p.CanParse(It.IsAny<string>(), It.IsAny<string>())).Returns(true);
        parser.Setup(p => p.ParseAsync(It.IsAny<Stream>(), It.IsAny<CancellationToken>())).ReturnsAsync(parseResult);

        var transactionLogRepo = new Mock<ITransactionLogRepository>();
        transactionLogRepo
            .Setup(x => x.AddAsync(It.IsAny<TransactionLog>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((TransactionLog log, CancellationToken _) => log);

        var unitOfWork = new Mock<IUnitOfWork>();
        unitOfWork.SetupGet(x => x.TransactionLogs).Returns(transactionLogRepo.Object);
        unitOfWork.SetupGet(x => x.TransactionRecords).Returns(Mock.Of<ITransactionRecordRepository>());
        unitOfWork.SetupGet(x => x.FinancialStatements).Returns(Mock.Of<IFinancialStatementRepository>());
        var borrowerRepo = new Mock<IBorrowerRepository>();
        borrowerRepo.Setup(x => x.GetByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Borrower?)null);
        unitOfWork.SetupGet(x => x.Borrowers).Returns(borrowerRepo.Object);
        unitOfWork.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var currentUser = new Mock<ICurrentUser>();
        currentUser.SetupGet(x => x.UserId).Returns(userId.ToString());

        var ai = new Mock<ITransactionCategorizationAiService>();
        ai.Setup(x => x.CategorizeAsync(It.IsAny<IReadOnlyList<TransactionDescriptionInput>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<GptCategorizationResult>?)null);

        var sut = new UploadTransactionLogCommandHandler(
            unitOfWork.Object,
            new TransactionParserResolver([parser.Object]),
            new TransactionCategorizationEngine(),
            new RecurrenceDetector(),
            ai.Object,
            Mock.Of<IPublisher>(),
            currentUser.Object,
            Mock.Of<ILogger<UploadTransactionLogCommandHandler>>());

        var command = new UploadTransactionLogCommand(
            "statement.csv",
            100,
            "text/csv",
            new MemoryStream(new byte[] { 1 }),
            null);

        // Act
        var result = await sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.ParseStatus.Should().Be(ParseStatus.PartiallyParsed);
    }

    [Fact]
    public async Task Handle_WhenRowsContainTransferInterAccount_ExcludesTransfersFromGeneratedStatement()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var csvRows = new List<RawTransactionRow>
        {
            new(new DateOnly(2026, 01, 05), "SALARY CREDIT", 80_000m, TransactionType.Credit, 80_000m, 2),
            new(new DateOnly(2026, 01, 06), "SELF TRANSFER TO SAVINGS", 20_000m, TransactionType.Debit, 60_000m, 3),
            new(new DateOnly(2026, 01, 08), "HOUSE RENT", 20_000m, TransactionType.Debit, 40_000m, 4),
        };

        var parseResult = new ParseResult(csvRows, [], "HDFC Bank", null);
        var parser = new Mock<ITransactionParser>();
        parser.Setup(p => p.CanParse(It.IsAny<string>(), It.IsAny<string>())).Returns(true);
        parser.Setup(p => p.ParseAsync(It.IsAny<Stream>(), It.IsAny<CancellationToken>())).ReturnsAsync(parseResult);

        var transactionLogRepo = new Mock<ITransactionLogRepository>();
        var transactionRecordRepo = new Mock<ITransactionRecordRepository>();
        var statementRepo = new Mock<IFinancialStatementRepository>();
        var borrowerRepo = new Mock<IBorrowerRepository>();

        transactionLogRepo
            .Setup(x => x.AddAsync(It.IsAny<TransactionLog>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((TransactionLog log, CancellationToken _) => log);

        borrowerRepo
            .Setup(x => x.GetByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Borrower { Id = Guid.NewGuid(), UserId = userId });

        var unitOfWork = new Mock<IUnitOfWork>();
        unitOfWork.SetupGet(x => x.TransactionLogs).Returns(transactionLogRepo.Object);
        unitOfWork.SetupGet(x => x.TransactionRecords).Returns(transactionRecordRepo.Object);
        unitOfWork.SetupGet(x => x.FinancialStatements).Returns(statementRepo.Object);
        unitOfWork.SetupGet(x => x.Borrowers).Returns(borrowerRepo.Object);
        unitOfWork.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var currentUser = new Mock<ICurrentUser>();
        currentUser.SetupGet(x => x.UserId).Returns(userId.ToString());

        var categorizationAi = new Mock<ITransactionCategorizationAiService>();
        categorizationAi
            .Setup(x => x.CategorizeAsync(It.IsAny<IReadOnlyList<TransactionDescriptionInput>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
            [
                new GptCategorizationResult("SALARY CREDIT", true, "Salary / Wages", null, 0.99m, true),
                new GptCategorizationResult("SELF TRANSFER TO SAVINGS", false, "Transfer (Inter-Account)", null, 0.99m, false),
                new GptCategorizationResult("HOUSE RENT", false, "Rent / Lease", null, 0.99m, true),
            ]);

        var sut = new UploadTransactionLogCommandHandler(
            unitOfWork.Object,
            new TransactionParserResolver([parser.Object]),
            new TransactionCategorizationEngine(),
            new RecurrenceDetector(),
            categorizationAi.Object,
            Mock.Of<IPublisher>(),
            currentUser.Object,
            Mock.Of<ILogger<UploadTransactionLogCommandHandler>>());

        var command = new UploadTransactionLogCommand(
            "statement.csv",
            200,
            "text/csv",
            new MemoryStream(new byte[] { 1, 2, 3 }),
            "HDFC");

        // Act
        var result = await sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        statementRepo.Verify(
            x => x.AddAsync(
                It.Is<FinancialStatement>(s =>
                    s.TotalIncome == 80_000m &&
                    s.TotalExpenses == 20_000m &&
                    s.NetSavings == 60_000m &&
                    s.TransactionCount == 2),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Handle_WhenParsingSucceeds_PublishesTransactionLogParsedEvent()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var borrowerId = Guid.NewGuid();
        var csvRows = new List<RawTransactionRow>
        {
            new(new DateOnly(2026, 01, 05), "SALARY", 50_000m, TransactionType.Credit, 50_000m, 2),
        };
        var parseResult = new ParseResult(csvRows, [], "SBI", null);
        var parser = new Mock<ITransactionParser>();
        parser.Setup(p => p.CanParse(It.IsAny<string>(), It.IsAny<string>())).Returns(true);
        parser.Setup(p => p.ParseAsync(It.IsAny<Stream>(), It.IsAny<CancellationToken>())).ReturnsAsync(parseResult);

        var transactionLogRepo = new Mock<ITransactionLogRepository>();
        transactionLogRepo
            .Setup(x => x.AddAsync(It.IsAny<TransactionLog>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((TransactionLog log, CancellationToken _) => log);

        var borrowerRepo = new Mock<IBorrowerRepository>();
        borrowerRepo
            .Setup(x => x.GetByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Borrower { Id = borrowerId, UserId = userId });

        var unitOfWork = new Mock<IUnitOfWork>();
        unitOfWork.SetupGet(x => x.TransactionLogs).Returns(transactionLogRepo.Object);
        unitOfWork.SetupGet(x => x.TransactionRecords).Returns(Mock.Of<ITransactionRecordRepository>());
        unitOfWork.SetupGet(x => x.FinancialStatements).Returns(Mock.Of<IFinancialStatementRepository>());
        unitOfWork.SetupGet(x => x.Borrowers).Returns(borrowerRepo.Object);
        unitOfWork.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var currentUser = new Mock<ICurrentUser>();
        currentUser.SetupGet(x => x.UserId).Returns(userId.ToString());

        var ai = new Mock<ITransactionCategorizationAiService>();
        ai.Setup(x => x.CategorizeAsync(It.IsAny<IReadOnlyList<TransactionDescriptionInput>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<GptCategorizationResult>?)null);

        TransactionLogParsedEvent? captured = null;
        var publisher = new Mock<IPublisher>();
        publisher
            .Setup(p => p.Publish(It.IsAny<TransactionLogParsedEvent>(), It.IsAny<CancellationToken>()))
            .Callback<object, CancellationToken>((evt, _) => captured = (TransactionLogParsedEvent)evt)
            .Returns(Task.CompletedTask);

        var sut = new UploadTransactionLogCommandHandler(
            unitOfWork.Object,
            new TransactionParserResolver([parser.Object]),
            new TransactionCategorizationEngine(),
            new RecurrenceDetector(),
            ai.Object,
            publisher.Object,
            currentUser.Object,
            Mock.Of<ILogger<UploadTransactionLogCommandHandler>>());

        var command = new UploadTransactionLogCommand(
            "statement.csv",
            100,
            "text/csv",
            new MemoryStream(new byte[] { 1 }),
            "SBI");

        // Act
        var result = await sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!.UserId.Should().Be(userId);
        captured.BorrowerId.Should().Be(borrowerId);
        captured.RecordCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_WhenParsingFails_DoesNotPublishEvent()
    {
        // Arrange: parser throws → upload handler marks log Failed and must not publish.
        var userId = Guid.NewGuid();
        var parser = new Mock<ITransactionParser>();
        parser.Setup(p => p.CanParse(It.IsAny<string>(), It.IsAny<string>())).Returns(true);
        parser.Setup(p => p.ParseAsync(It.IsAny<Stream>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("malformed csv"));

        var transactionLogRepo = new Mock<ITransactionLogRepository>();
        transactionLogRepo
            .Setup(x => x.AddAsync(It.IsAny<TransactionLog>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((TransactionLog log, CancellationToken _) => log);

        var unitOfWork = new Mock<IUnitOfWork>();
        unitOfWork.SetupGet(x => x.TransactionLogs).Returns(transactionLogRepo.Object);
        unitOfWork.SetupGet(x => x.TransactionRecords).Returns(Mock.Of<ITransactionRecordRepository>());
        unitOfWork.SetupGet(x => x.FinancialStatements).Returns(Mock.Of<IFinancialStatementRepository>());
        unitOfWork.SetupGet(x => x.Borrowers).Returns(Mock.Of<IBorrowerRepository>());
        unitOfWork.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var currentUser = new Mock<ICurrentUser>();
        currentUser.SetupGet(x => x.UserId).Returns(userId.ToString());

        var ai = new Mock<ITransactionCategorizationAiService>();
        ai.Setup(x => x.CategorizeAsync(It.IsAny<IReadOnlyList<TransactionDescriptionInput>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<GptCategorizationResult>?)null);

        var publisher = new Mock<IPublisher>();

        var sut = new UploadTransactionLogCommandHandler(
            unitOfWork.Object,
            new TransactionParserResolver([parser.Object]),
            new TransactionCategorizationEngine(),
            new RecurrenceDetector(),
            ai.Object,
            publisher.Object,
            currentUser.Object,
            Mock.Of<ILogger<UploadTransactionLogCommandHandler>>());

        var command = new UploadTransactionLogCommand(
            "statement.csv",
            100,
            "text/csv",
            new MemoryStream(new byte[] { 1 }),
            null);

        // Act
        var result = await sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.ParseStatus.Should().Be(ParseStatus.Failed);
        publisher.Verify(p => p.Publish(It.IsAny<TransactionLogParsedEvent>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Handle_WhenPublisherThrows_UploadStillSucceeds()
    {
        // Arrange: a subscriber exception on inline MediatR publisher must not
        // fail the upload (parsing already committed before publishing).
        var userId = Guid.NewGuid();
        var csvRows = new List<RawTransactionRow>
        {
            new(new DateOnly(2026, 01, 05), "SALARY", 50_000m, TransactionType.Credit, 50_000m, 2),
        };
        var parseResult = new ParseResult(csvRows, [], "SBI", null);
        var parser = new Mock<ITransactionParser>();
        parser.Setup(p => p.CanParse(It.IsAny<string>(), It.IsAny<string>())).Returns(true);
        parser.Setup(p => p.ParseAsync(It.IsAny<Stream>(), It.IsAny<CancellationToken>())).ReturnsAsync(parseResult);

        var transactionLogRepo = new Mock<ITransactionLogRepository>();
        transactionLogRepo
            .Setup(x => x.AddAsync(It.IsAny<TransactionLog>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((TransactionLog log, CancellationToken _) => log);

        var borrowerRepo = new Mock<IBorrowerRepository>();
        borrowerRepo.Setup(x => x.GetByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Borrower { Id = Guid.NewGuid(), UserId = userId });

        var unitOfWork = new Mock<IUnitOfWork>();
        unitOfWork.SetupGet(x => x.TransactionLogs).Returns(transactionLogRepo.Object);
        unitOfWork.SetupGet(x => x.TransactionRecords).Returns(Mock.Of<ITransactionRecordRepository>());
        unitOfWork.SetupGet(x => x.FinancialStatements).Returns(Mock.Of<IFinancialStatementRepository>());
        unitOfWork.SetupGet(x => x.Borrowers).Returns(borrowerRepo.Object);
        unitOfWork.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var currentUser = new Mock<ICurrentUser>();
        currentUser.SetupGet(x => x.UserId).Returns(userId.ToString());

        var ai = new Mock<ITransactionCategorizationAiService>();
        ai.Setup(x => x.CategorizeAsync(It.IsAny<IReadOnlyList<TransactionDescriptionInput>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<GptCategorizationResult>?)null);

        var publisher = new Mock<IPublisher>();
        publisher
            .Setup(p => p.Publish(It.IsAny<TransactionLogParsedEvent>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("subscriber boom"));

        var sut = new UploadTransactionLogCommandHandler(
            unitOfWork.Object,
            new TransactionParserResolver([parser.Object]),
            new TransactionCategorizationEngine(),
            new RecurrenceDetector(),
            ai.Object,
            publisher.Object,
            currentUser.Object,
            Mock.Of<ILogger<UploadTransactionLogCommandHandler>>());

        var command = new UploadTransactionLogCommand(
            "statement.csv",
            100,
            "text/csv",
            new MemoryStream(new byte[] { 1 }),
            "SBI");

        // Act
        var result = await sut.Handle(command, CancellationToken.None);

        // Assert: upload remains successful even though orchestration publish failed.
        result.IsSuccess.Should().BeTrue();
        result.Value!.ParseStatus.Should().Be(ParseStatus.Parsed);
    }

    [Fact]
    public async Task Handle_UsesCancellationTokenNoneForPublishing()
    {
        // Arrange: the upload is persisted before publishing, so a client cancel
        // after the commit must not skip orchestration. The handler is expected
        // to publish with CancellationToken.None.
        var userId = Guid.NewGuid();
        var csvRows = new List<RawTransactionRow>
        {
            new(new DateOnly(2026, 01, 05), "SALARY", 50_000m, TransactionType.Credit, 50_000m, 2),
        };
        var parseResult = new ParseResult(csvRows, [], "SBI", null);
        var parser = new Mock<ITransactionParser>();
        parser.Setup(p => p.CanParse(It.IsAny<string>(), It.IsAny<string>())).Returns(true);
        parser.Setup(p => p.ParseAsync(It.IsAny<Stream>(), It.IsAny<CancellationToken>())).ReturnsAsync(parseResult);

        var transactionLogRepo = new Mock<ITransactionLogRepository>();
        transactionLogRepo
            .Setup(x => x.AddAsync(It.IsAny<TransactionLog>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((TransactionLog log, CancellationToken _) => log);
        var borrowerRepo = new Mock<IBorrowerRepository>();
        borrowerRepo.Setup(x => x.GetByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Borrower { Id = Guid.NewGuid(), UserId = userId });
        var unitOfWork = new Mock<IUnitOfWork>();
        unitOfWork.SetupGet(x => x.TransactionLogs).Returns(transactionLogRepo.Object);
        unitOfWork.SetupGet(x => x.TransactionRecords).Returns(Mock.Of<ITransactionRecordRepository>());
        unitOfWork.SetupGet(x => x.FinancialStatements).Returns(Mock.Of<IFinancialStatementRepository>());
        unitOfWork.SetupGet(x => x.Borrowers).Returns(borrowerRepo.Object);
        unitOfWork.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var currentUser = new Mock<ICurrentUser>();
        currentUser.SetupGet(x => x.UserId).Returns(userId.ToString());

        var ai = new Mock<ITransactionCategorizationAiService>();
        ai.Setup(x => x.CategorizeAsync(It.IsAny<IReadOnlyList<TransactionDescriptionInput>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<GptCategorizationResult>?)null);

        CancellationToken capturedToken = new CancellationTokenSource().Token;
        var publisher = new Mock<IPublisher>();
        publisher
            .Setup(p => p.Publish(It.IsAny<TransactionLogParsedEvent>(), It.IsAny<CancellationToken>()))
            .Callback<object, CancellationToken>((_, t) => capturedToken = t)
            .Returns(Task.CompletedTask);

        var sut = new UploadTransactionLogCommandHandler(
            unitOfWork.Object,
            new TransactionParserResolver([parser.Object]),
            new TransactionCategorizationEngine(),
            new RecurrenceDetector(),
            ai.Object,
            publisher.Object,
            currentUser.Object,
            Mock.Of<ILogger<UploadTransactionLogCommandHandler>>());

        // Act — caller passes a live token to Handle; publishing must ignore it.
        using var cts = new CancellationTokenSource();
        var command = new UploadTransactionLogCommand("s.csv", 100, "text/csv", new MemoryStream([1]), "SBI");
        var result = await sut.Handle(command, cts.Token);

        // Assert
        result.IsSuccess.Should().BeTrue();
        capturedToken.Should().Be(CancellationToken.None);
    }
}
