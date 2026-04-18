using System.Text;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using VelocityCredit.Application.Abstractions.Repositories.Admin;
using VelocityCredit.Application.Admin.Commands.Export;
using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.Enums;
using VelocityCredit.UnitTests.TestHelpers.Fixtures;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Admin.Commands.Reconciliation;

[Trait("Category", "Unit")]
[Trait("Feature", "Reconciliation")]
public class ExportReconciliationReportCommandHandlerTests
{
    private static ReconciliationReport CreateReport()
    {
        return ReconciliationReport.Create(
            periodStart: DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-10)),
            periodEnd: DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1)),
            generatedBy: Guid.NewGuid());
    }

    private static ReconciliationItem CreateItem(Guid reportId)
    {
        return ReconciliationItem.CreateMatched(
            reportId: reportId,
            paymentId: Guid.NewGuid(),
            razorpayPaymentId: "pay_abc",
            settlementId: "setl_1",
            dbAmount: 100.00m,
            razorpayAmount: 100.00m,
            fee: 2.0m,
            tax: 0.5m,
            paymentNumber: "PAY-001",
            loanNumber: null,
            borrowerName: null);
    }

    private static (ExportReconciliationReportCommandHandler sut,
                    CommandHandlerTestFixture<ExportReconciliationReportCommandHandler> fx,
                    Mock<IReconciliationReportRepository> reportRepo,
                    Mock<IReconciliationItemRepository> itemRepo)
        BuildSut(ReconciliationReport? report, IReadOnlyList<ReconciliationItem>? items)
    {
        var fx = new CommandHandlerTestFixture<ExportReconciliationReportCommandHandler>();

        var reportRepo = new Mock<IReconciliationReportRepository>();
        reportRepo.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(report);

        var itemRepo = new Mock<IReconciliationItemRepository>();
        itemRepo.Setup(r => r.GetByReportIdAsync(
                It.IsAny<Guid>(),
                It.IsAny<ReconciliationMatchStatus?>(),
                It.IsAny<ReconciliationResolution?>(),
                It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((items ?? [], items?.Count ?? 0));

        fx.MockUnitOfWork.Setup(u => u.ReconciliationReports).Returns(reportRepo.Object);
        fx.MockUnitOfWork.Setup(u => u.ReconciliationItems).Returns(itemRepo.Object);

        var sut = new ExportReconciliationReportCommandHandler(
            fx.MockUnitOfWork.Object,
            NullLogger<ExportReconciliationReportCommandHandler>.Instance);

        return (sut, fx, reportRepo, itemRepo);
    }

    [Fact]
    public async Task Handle_EmptyReportId_ReturnsFailure()
    {
        var (sut, _, _, _) = BuildSut(null, null);

        var result = await sut.Handle(
            new ExportReconciliationReportCommand(Guid.Empty, ExportFormat.CSV),
            CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("ReportId");
    }

    [Fact]
    public async Task Handle_UnsupportedFormat_ReturnsFailure()
    {
        var (sut, _, _, _) = BuildSut(CreateReport(), null);

        var result = await sut.Handle(
            new ExportReconciliationReportCommand(Guid.NewGuid(), ExportFormat.Excel),
            CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("Excel");
    }

    [Fact]
    public async Task Handle_ReportNotFound_ReturnsFailure()
    {
        var (sut, _, _, _) = BuildSut(report: null, items: null);

        var result = await sut.Handle(
            new ExportReconciliationReportCommand(Guid.NewGuid(), ExportFormat.CSV),
            CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("not found");
    }

    [Fact]
    public async Task Handle_ReportWithNoItems_ReturnsHeaderOnlyCsv()
    {
        var report = CreateReport();
        var (sut, _, _, _) = BuildSut(report, items: []);

        var result = await sut.Handle(
            new ExportReconciliationReportCommand(report.Id, ExportFormat.CSV),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var text = Encoding.UTF8.GetString(result.Value!);
        // UTF-8 BOM should be present.
        result.Value!.Length.Should().BeGreaterThan(3);
        result.Value.Take(3).Should().Equal(Encoding.UTF8.GetPreamble());

        text.Should().Contain("ItemId");
        text.Should().Contain("MatchStatus");
        // No data rows — splitting by CRLF yields header + trailing empty.
        var lines = text.TrimEnd('\r', '\n').Split("\r\n");
        lines.Length.Should().Be(1);
    }

    [Fact]
    public async Task Handle_ReportWithItems_WritesRows()
    {
        var report = CreateReport();
        var item1 = CreateItem(report.Id);
        var item2 = CreateItem(report.Id);
        var (sut, _, _, itemRepo) = BuildSut(report, items: [item1, item2]);

        var result = await sut.Handle(
            new ExportReconciliationReportCommand(report.Id, ExportFormat.CSV),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var text = Encoding.UTF8.GetString(result.Value!);

        text.Should().Contain("pay_abc");
        text.Should().Contain("PAY-001");
        text.Should().Contain("100.00");

        var lines = text.TrimEnd('\r', '\n').Split("\r\n");
        lines.Length.Should().Be(3); // header + 2 items

        // At least one call to GetByReportIdAsync with page 1.
        itemRepo.Verify(r => r.GetByReportIdAsync(
            report.Id, null, null, 1, It.IsAny<int>(), It.IsAny<CancellationToken>()),
            Times.AtLeastOnce);
    }
}
