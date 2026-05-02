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
using VelocityCredit.Infrastructure.Services.Razorpay;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.Services;

[Trait("Category", "Unit")]
[Trait("Feature", "Reconciliation")]
public class ReconciliationEngineTests
{
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly Mock<IRazorpaySettlementService> _settlementService = new();
    private readonly Mock<IRazorpayChargebackSource> _chargebackSource = new();
    private readonly Mock<IReconciliationReportRepository> _reportRepo = new();
    private readonly Mock<IReconciliationItemRepository> _itemRepo = new();
    private readonly Mock<IPaymentRepository> _paymentRepo = new();
    private readonly Mock<IDisputeRepository> _disputeRepo = new();

    private readonly ReconciliationEngine _sut;

    public ReconciliationEngineTests()
    {
        _unitOfWork.Setup(x => x.ReconciliationReports).Returns(_reportRepo.Object);
        _unitOfWork.Setup(x => x.ReconciliationItems).Returns(_itemRepo.Object);
        _unitOfWork.Setup(x => x.Payments).Returns(_paymentRepo.Object);
        _unitOfWork.Setup(x => x.Disputes).Returns(_disputeRepo.Object);
        _unitOfWork.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        // Default: no captured payments in the DB (tests override as needed).
        _paymentRepo
            .Setup(x => x.GetCapturedInRangeAsync(
                It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<Payment>());

        // Default: empty disputes lane (tests override as needed).
        _chargebackSource
            .Setup(x => x.GetChargebacksAsync(It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<DisputesReconciliation.ChargebackAdjustment>());
        _disputeRepo
            .Setup(x => x.ListAsync(
                It.IsAny<VelocityCredit.Domain.Enums.DisputeStatus?>(),
                It.IsAny<DateTime?>(), It.IsAny<DateTime?>(),
                It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(((IReadOnlyList<Dispute>)Array.Empty<Dispute>(), 0));

        var options = Options.Create(new ReconciliationOptions());

        _sut = new ReconciliationEngine(
            _unitOfWork.Object,
            _settlementService.Object,
            _chargebackSource.Object,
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

    // ─── Phase 04 §28 Disputes lane ────────────────────────────────────────

    [Fact]
    public async Task RunAsync_DisputesLane_Persists_MissingInRazorpay_For_Open_Dispute_Without_Chargeback()
    {
        // Arrange: empty settlements, one Open dispute in DB, zero chargebacks.
        var start = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-10));
        var end = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1));
        var userId = Guid.NewGuid();

        _settlementService
            .Setup(x => x.GetSettlementsAsync(start, end, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<RazorpaySettlementEntry>());

        var dispute = new Dispute
        {
            Id = Guid.NewGuid(),
            RazorpayDisputeId = "disp_abc",
            Amount = 500m,
            Status = VelocityCredit.Domain.Enums.DisputeStatus.Open,
        };

        _disputeRepo
            .Setup(x => x.ListAsync(
                VelocityCredit.Domain.Enums.DisputeStatus.Open,
                It.IsAny<DateTime?>(), It.IsAny<DateTime?>(),
                It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(((IReadOnlyList<Dispute>)new[] { dispute }, 1));

        IEnumerable<ReconciliationItem>? captured = null;
        _itemRepo
            .Setup(x => x.AddRangeAsync(It.IsAny<IEnumerable<ReconciliationItem>>(), It.IsAny<CancellationToken>()))
            .Callback<IEnumerable<ReconciliationItem>, CancellationToken>((items, _) => captured = items.ToList())
            .Returns(Task.CompletedTask);

        // Act
        await _sut.RunAsync(start, end, userId);

        // Assert: exactly one dispute-lane row, status MissingInRazorpay, marker prefix "dispute:".
        captured.Should().NotBeNull();
        var disputeRows = captured!.Where(i => i.RazorpaySettlementId is not null
            && (i.RazorpaySettlementId.StartsWith("dispute:") || i.RazorpaySettlementId.StartsWith("chargeback:"))).ToList();
        disputeRows.Should().HaveCount(1);
        disputeRows[0].MatchStatus.Should().Be(VelocityCredit.Domain.Enums.ReconciliationMatchStatus.MissingInRazorpay);
        disputeRows[0].RazorpaySettlementId.Should().Be("dispute:disp_abc");
        disputeRows[0].ExpectedAmount.Should().Be(500m);
        disputeRows[0].ActualAmount.Should().Be(0m);
    }

    [Fact]
    public async Task RunAsync_DisputesLane_Persists_UnmatchedInRazorpay_For_Chargeback_Without_Dispute()
    {
        // Arrange: empty settlements, no DB disputes, one chargeback adjustment.
        var start = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-10));
        var end = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1));
        var userId = Guid.NewGuid();

        _settlementService
            .Setup(x => x.GetSettlementsAsync(start, end, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<RazorpaySettlementEntry>());

        _chargebackSource
            .Setup(x => x.GetChargebacksAsync(start, end, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[]
            {
                new DisputesReconciliation.ChargebackAdjustment(
                    AdjustmentId: "adj_001",
                    PaymentId: "pay_789",
                    DisputeId: null,
                    Amount: 1500m,
                    DescribedAt: DateTimeOffset.UtcNow),
            });

        IEnumerable<ReconciliationItem>? captured = null;
        _itemRepo
            .Setup(x => x.AddRangeAsync(It.IsAny<IEnumerable<ReconciliationItem>>(), It.IsAny<CancellationToken>()))
            .Callback<IEnumerable<ReconciliationItem>, CancellationToken>((items, _) => captured = items.ToList())
            .Returns(Task.CompletedTask);

        // Act
        await _sut.RunAsync(start, end, userId);

        // Assert: dispute-lane row carries the adjustment id marker and UnmatchedInRazorpay status.
        var row = captured!.Single(i => i.RazorpaySettlementId == "chargeback:adj_001");
        row.MatchStatus.Should().Be(VelocityCredit.Domain.Enums.ReconciliationMatchStatus.UnmatchedInRazorpay);
        row.ActualAmount.Should().Be(1500m);
        row.ExpectedAmount.Should().Be(0m);
        row.RazorpayPaymentId.Should().Be("pay_789");
    }

    [Fact]
    public async Task RunAsync_DisputesLane_Failure_Does_Not_Fail_Whole_Report()
    {
        // Arrange: chargeback source throws; payments lane is otherwise clean.
        var start = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-10));
        var end = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1));
        var userId = Guid.NewGuid();

        _settlementService
            .Setup(x => x.GetSettlementsAsync(start, end, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<RazorpaySettlementEntry>());
        _chargebackSource
            .Setup(x => x.GetChargebacksAsync(start, end, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("upstream blew up"));

        // Act + Assert: report still completes (does not throw).
        var result = await _sut.RunAsync(start, end, userId);
        result.ReportId.Should().NotBeEmpty();
    }
}
