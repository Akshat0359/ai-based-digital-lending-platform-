using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Repositories.Analytics;
using VelocityCredit.Application.Analytics.Commands;
using VelocityCredit.Application.Analytics.Handlers;
using VelocityCredit.Domain.Entities.Analytics;
using VelocityCredit.Domain.Enums;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Analytics;

[Trait("Category", "Unit")]
[Trait("Feature", "Analytics")]
public class OverrideCategoryCommandHandlerTests
{
    [Fact]
    public async Task Handle_WhenRecordFound_RegeneratesFinancialStatement()
    {
        // Arrange: one record exists, plus a sibling; statement already exists.
        var userId = Guid.NewGuid();
        var logId = Guid.NewGuid();
        var target = new TransactionRecord
        {
            Id = Guid.NewGuid(),
            TransactionLogId = logId,
            TransactionDate = new DateOnly(2026, 03, 01),
            Description = "AMAZON",
            Amount = 500m,
            TransactionType = TransactionType.Debit,
            Category = "Uncategorized",
            RowNumber = 2,
        };
        var sibling = new TransactionRecord
        {
            Id = Guid.NewGuid(),
            TransactionLogId = logId,
            TransactionDate = new DateOnly(2026, 03, 05),
            Description = "SALARY",
            Amount = 50_000m,
            TransactionType = TransactionType.Credit,
            Category = "Salary / Wages",
            RowNumber = 3,
        };

        var statement = new FinancialStatement
        {
            TransactionLogId = logId,
            UserId = userId,
            TransactionCount = 1,          // stale, will be updated by Regenerate
            TotalIncome = 0,
            TotalExpenses = 0,
        };

        var recordRepo = new Mock<ITransactionRecordRepository>();
        recordRepo.Setup(r => r.GetByIdAsync(target.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(target);
        recordRepo.Setup(r => r.GetAllByLogIdAsync(logId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([target, sibling]);

        var statementRepo = new Mock<IFinancialStatementRepository>();
        statementRepo.Setup(r => r.GetByTransactionLogIdAsync(logId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(statement);

        var uow = new Mock<IUnitOfWork>();
        uow.SetupGet(x => x.TransactionRecords).Returns(recordRepo.Object);
        uow.SetupGet(x => x.FinancialStatements).Returns(statementRepo.Object);
        uow.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var currentUser = new Mock<ICurrentUser>();
        currentUser.SetupGet(x => x.UserId).Returns(userId.ToString());

        var sut = new OverrideCategoryCommandHandler(
            uow.Object,
            currentUser.Object,
            Mock.Of<ILogger<OverrideCategoryCommandHandler>>());

        var command = new OverrideCategoryCommand(target.Id, "Shopping & Retail", null);

        // Act
        var result = await sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();

        // Regenerate must have recomputed aggregates using BOTH records and
        // must have used the *updated* target category (overridden → Shopping).
        statement.TransactionCount.Should().Be(2);
        statement.TotalIncome.Should().Be(50_000m);
        statement.TotalExpenses.Should().Be(500m);

        statementRepo.Verify(
            r => r.UpdateAsync(statement, It.IsAny<byte[]>(), It.IsAny<CancellationToken>()),
            Times.Once);
        recordRepo.Verify(
            r => r.UpdateAsync(target, It.IsAny<byte[]>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Handle_WhenNoStatementExists_StillSucceeds()
    {
        var userId = Guid.NewGuid();
        var logId = Guid.NewGuid();
        var record = new TransactionRecord
        {
            Id = Guid.NewGuid(),
            TransactionLogId = logId,
            Description = "X",
            Amount = 1m,
            TransactionType = TransactionType.Debit,
            Category = "Uncategorized",
            TransactionDate = new DateOnly(2026, 1, 1),
            RowNumber = 1,
        };

        var recordRepo = new Mock<ITransactionRecordRepository>();
        recordRepo.Setup(r => r.GetByIdAsync(record.Id, It.IsAny<CancellationToken>())).ReturnsAsync(record);

        var statementRepo = new Mock<IFinancialStatementRepository>();
        statementRepo.Setup(r => r.GetByTransactionLogIdAsync(logId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((FinancialStatement?)null);

        var uow = new Mock<IUnitOfWork>();
        uow.SetupGet(x => x.TransactionRecords).Returns(recordRepo.Object);
        uow.SetupGet(x => x.FinancialStatements).Returns(statementRepo.Object);
        uow.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var currentUser = new Mock<ICurrentUser>();
        currentUser.SetupGet(x => x.UserId).Returns(userId.ToString());

        var sut = new OverrideCategoryCommandHandler(
            uow.Object,
            currentUser.Object,
            Mock.Of<ILogger<OverrideCategoryCommandHandler>>());

        var result = await sut.Handle(new OverrideCategoryCommand(record.Id, "Shopping & Retail", null), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        statementRepo.Verify(
            r => r.UpdateAsync(It.IsAny<FinancialStatement>(), It.IsAny<byte[]>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Handle_WhenRecordMissing_ReturnsFailure()
    {
        var userId = Guid.NewGuid();
        var recordRepo = new Mock<ITransactionRecordRepository>();
        recordRepo.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((TransactionRecord?)null);

        var uow = new Mock<IUnitOfWork>();
        uow.SetupGet(x => x.TransactionRecords).Returns(recordRepo.Object);
        uow.SetupGet(x => x.FinancialStatements).Returns(Mock.Of<IFinancialStatementRepository>());

        var currentUser = new Mock<ICurrentUser>();
        currentUser.SetupGet(x => x.UserId).Returns(userId.ToString());

        var sut = new OverrideCategoryCommandHandler(
            uow.Object,
            currentUser.Object,
            Mock.Of<ILogger<OverrideCategoryCommandHandler>>());

        var result = await sut.Handle(new OverrideCategoryCommand(Guid.NewGuid(), "Shopping & Retail", null), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("not found");
    }
}
