using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Repositories.Admin;
using VelocityCredit.Application.Abstractions.Repositories.Payments;
using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Infrastructure.Options;
using VelocityCredit.Infrastructure.Services;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.Services;

[Trait("Category", "Unit")]
[Trait("Feature", "Reconciliation")]
public class ReconciliationEngineTests
{
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly Mock<IRazorpaySettlementService> _settlementService = new();
    private readonly Mock<IReconciliationReportRepository> _reportRepo = new();
    private readonly Mock<IReconciliationItemRepository> _itemRepo = new();
    private readonly Mock<IPaymentRepository> _paymentRepo = new();

    private readonly ReconciliationEngine _sut;

    public ReconciliationEngineTests()
    {
        _unitOfWork.Setup(x => x.ReconciliationReports).Returns(_reportRepo.Object);
        _unitOfWork.Setup(x => x.ReconciliationItems).Returns(_itemRepo.Object);
        _unitOfWork.Setup(x => x.Payments).Returns(_paymentRepo.Object);
        _unitOfWork.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        // Default: no captured payments in the DB (tests override as needed).
        _paymentRepo
            .Setup(x => x.GetCapturedInRangeAsync(
                It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<Payment>());

        var options = Options.Create(new ReconciliationOptions());

        _sut = new ReconciliationEngine(
            _unitOfWork.Object,
            _settlementService.Object,
            options,
            new Mock<ILogger<ReconciliationEngine>>().Object);
    }

    [Fact]
    public async Task RunAsync_NoSettlements_CreatesReportWithZeroCounts()
    {
        var start = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-10));
        var end = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1));
        var userId = Guid.NewGuid();

        _settlementService
            .Setup(x => x.GetSettlementsAsync(start, end, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<RazorpaySettlementEntry>());

        var result = await _sut.RunAsync(start, end, userId);

        result.MatchedCount.Should().Be(0);
        result.UnmatchedInRazorpayCount.Should().Be(0);
        result.MissingInRazorpayCount.Should().Be(0);
        result.AmountMismatchCount.Should().Be(0);
        result.TotalRazorpayAmount.Should().Be(0m);
        result.TotalDbAmount.Should().Be(0m);

        _reportRepo.Verify(
            x => x.AddAsync(It.IsAny<ReconciliationReport>(), It.IsAny<CancellationToken>()),
            Times.Once);
        _unitOfWork.Verify(
            x => x.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.AtLeast(2));
    }

    [Fact]
    public async Task RunAsync_WithSettlements_CreatesReportAndItems()
    {
        var start = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-10));
        var end = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1));
        var userId = Guid.NewGuid();

        var settlements = new List<RazorpaySettlementEntry>
        {
            new("pay_123", "set_001", 1000m, 20m, 3.6m, DateTimeOffset.UtcNow.AddDays(-5), "upi", "ord_1"),
            new("pay_456", "set_001", 2000m, 40m, 7.2m, DateTimeOffset.UtcNow.AddDays(-4), "card", "ord_2"),
        };

        _settlementService
            .Setup(x => x.GetSettlementsAsync(start, end, It.IsAny<CancellationToken>()))
            .ReturnsAsync(settlements);

        var result = await _sut.RunAsync(start, end, userId);

        result.ReportId.Should().NotBeEmpty();
        result.UnmatchedInRazorpayCount.Should().Be(2);
        result.TotalRazorpayAmount.Should().Be(3000m);

        _itemRepo.Verify(
            x => x.AddRangeAsync(It.IsAny<IEnumerable<ReconciliationItem>>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task RunAsync_SettlementServiceThrows_MarksReportFailed()
    {
        var start = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-10));
        var end = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1));
        var userId = Guid.NewGuid();

        _settlementService
            .Setup(x => x.GetSettlementsAsync(start, end, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("Razorpay API down"));

        var act = () => _sut.RunAsync(start, end, userId);

        await act.Should().ThrowAsync<HttpRequestException>();

        _unitOfWork.Verify(
            x => x.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.AtLeast(2));
    }
}
