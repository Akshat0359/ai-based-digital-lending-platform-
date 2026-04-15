using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.Enums;
using FluentAssertions;
using Xunit;

namespace VelocityCredit.UnitTests.Domain.Entities.Admin;

[Trait("Category", "Unit")]
[Trait("Feature", "Reconciliation")]
[Trait("Entity", "ReconciliationReport")]
public class ReconciliationReportTests
{
    private readonly Guid _adminUserId = Guid.NewGuid();

    // ── Create ────────────────────────────────────────────────────────────────

    [Fact]
    public void Create_WithValidArgs_ReturnsReportWithPendingStatus()
    {
        var start = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-30));
        var end = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1));

        var report = ReconciliationReport.Create(start, end, _adminUserId);

        report.PeriodStart.Should().Be(start);
        report.PeriodEnd.Should().Be(end);
        report.GeneratedBy.Should().Be(_adminUserId);
        report.Status.Should().Be(ReconciliationReportStatus.Pending);
        report.Items.Should().BeEmpty();
    }

    [Fact]
    public void Create_WhenEndBeforeStart_ThrowsArgumentException()
    {
        var start = new DateOnly(2026, 3, 15);
        var end = new DateOnly(2026, 3, 10);

        var act = () => ReconciliationReport.Create(start, end, _adminUserId);
        act.Should().Throw<ArgumentException>().WithMessage("*end*after*");
    }

    [Fact]
    public void Create_WhenRangeExceeds90Days_ThrowsArgumentException()
    {
        var start = new DateOnly(2025, 1, 1);
        var end = new DateOnly(2025, 4, 1); // 91 inclusive days (diff = 90, exceeds limit)

        var act = () => ReconciliationReport.Create(start, end, _adminUserId);
        act.Should().Throw<ArgumentException>().WithMessage("*90 days*");
    }

    [Fact]
    public void Create_WhenRangeIsExactly90Days_Succeeds()
    {
        var start = new DateOnly(2025, 1, 1);
        var end = new DateOnly(2025, 3, 31); // 90 inclusive days (diff = 89)

        var report = ReconciliationReport.Create(start, end, _adminUserId);

        report.PeriodStart.Should().Be(start);
        report.PeriodEnd.Should().Be(end);
    }

    [Fact]
    public void Create_WhenEndInFuture_ThrowsArgumentException()
    {
        var start = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-5));
        var end = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5));

        var act = () => ReconciliationReport.Create(start, end, _adminUserId);
        act.Should().Throw<ArgumentException>().WithMessage("*future*");
    }

    [Fact]
    public void Create_WithEmptyGeneratedBy_ThrowsArgumentException()
    {
        var start = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-10));
        var end = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1));

        var act = () => ReconciliationReport.Create(start, end, Guid.Empty);
        act.Should().Throw<ArgumentException>().WithParameterName("generatedBy");
    }

    // ── MarkInProgress ────────────────────────────────────────────────────────

    [Fact]
    public void MarkInProgress_WhenPending_TransitionsToInProgress()
    {
        var report = CreateReport();
        report.MarkInProgress();

        report.Status.Should().Be(ReconciliationReportStatus.InProgress);
        report.StartedAt.Should().NotBeNull();
    }

    [Fact]
    public void MarkInProgress_WhenNotPending_ThrowsInvalidOperation()
    {
        var report = CreateReport();
        report.MarkInProgress();

        var act = () => report.MarkInProgress();
        act.Should().Throw<InvalidOperationException>();
    }

    // ── Complete ──────────────────────────────────────────────────────────────

    [Fact]
    public void Complete_WhenInProgress_TransitionsToCompleted()
    {
        var report = CreateReport();
        report.MarkInProgress();

        var stats = new ReconciliationStats(
            TotalRazorpayPayments: 100,
            TotalRazorpayAmount: 500_000m,
            TotalDbPayments: 98,
            TotalDbAmount: 490_000m,
            MatchedCount: 95,
            MatchedAmount: 475_000m,
            UnmatchedInRazorpayCount: 5,
            UnmatchedInRazorpayAmount: 25_000m,
            MissingInRazorpayCount: 3,
            MissingInRazorpayAmount: 15_000m,
            AmountMismatchCount: 2,
            RazorpaySettlementIds: "[\"settle_abc\"]");

        report.Complete(stats);

        report.Status.Should().Be(ReconciliationReportStatus.Completed);
        report.TotalRazorpayPayments.Should().Be(100);
        report.TotalRazorpayAmount.Should().Be(500_000m);
        report.MatchedCount.Should().Be(95);
        report.CompletedAt.Should().NotBeNull();
        report.RazorpaySettlementIds.Should().Be("[\"settle_abc\"]");
    }

    [Fact]
    public void Complete_WhenPending_ThrowsInvalidOperation()
    {
        var report = CreateReport();
        var stats = new ReconciliationStats(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

        var act = () => report.Complete(stats);
        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Complete_WithNullStats_ThrowsArgumentNullException()
    {
        var report = CreateReport();
        report.MarkInProgress();

        var act = () => report.Complete(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    // ── MarkFailed ────────────────────────────────────────────────────────────

    [Fact]
    public void MarkFailed_WhenInProgress_TransitionsToFailed()
    {
        var report = CreateReport();
        report.MarkInProgress();

        report.MarkFailed("Razorpay API timeout");

        report.Status.Should().Be(ReconciliationReportStatus.Failed);
        report.ErrorMessage.Should().Be("Razorpay API timeout");
        report.CompletedAt.Should().NotBeNull();
    }

    [Fact]
    public void MarkFailed_WhenPending_ThrowsInvalidOperation()
    {
        var report = CreateReport();
        var act = () => report.MarkFailed("error");
        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void MarkFailed_WithNullMessage_ThrowsArgumentException()
    {
        var report = CreateReport();
        report.MarkInProgress();

        var act = () => report.MarkFailed(null!);
        act.Should().Throw<ArgumentException>();
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private ReconciliationReport CreateReport()
    {
        var start = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-30));
        var end = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1));
        return ReconciliationReport.Create(start, end, _adminUserId);
    }
}
