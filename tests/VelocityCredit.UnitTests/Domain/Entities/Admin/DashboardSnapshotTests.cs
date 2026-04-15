using VelocityCredit.Domain.Entities.Admin;
using FluentAssertions;
using Xunit;

namespace VelocityCredit.UnitTests.Domain.Entities.Admin;

[Trait("Category", "Unit")]
[Trait("Feature", "Dashboard")]
[Trait("Entity", "DashboardSnapshot")]
public class DashboardSnapshotTests
{
    // ── Create ────────────────────────────────────────────────────────────────

    [Fact]
    public void Create_WithValidDate_ReturnsEmptySnapshot()
    {
        var date = new DateOnly(2026, 4, 1);
        var snapshot = DashboardSnapshot.Create(date);

        snapshot.SnapshotDate.Should().Be(date);
        snapshot.TotalRegisteredUsers.Should().Be(0);
        snapshot.ActiveLoansCount.Should().Be(0);
        snapshot.DefaultRate.Should().Be(0);
        snapshot.CollectionEfficiency.Should().Be(0);
        snapshot.GeneratedAt.Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromSeconds(5));
    }

    // ── UpdateMetrics ─────────────────────────────────────────────────────────

    [Fact]
    public void UpdateMetrics_SetsAllFields()
    {
        var snapshot = DashboardSnapshot.Create(new DateOnly(2026, 4, 1));
        var metrics = CreateSampleMetrics();

        snapshot.UpdateMetrics(metrics);

        snapshot.TotalRegisteredUsers.Should().Be(1000);
        snapshot.TotalKycVerifiedUsers.Should().Be(800);
        snapshot.ActiveLoansCount.Should().Be(500);
        snapshot.TotalDisbursedAmount.Should().Be(50_000_000m);
        snapshot.MonthlyDisbursedAmount.Should().Be(5_000_000m);
        snapshot.EmiExpectedThisMonth.Should().Be(2_000_000m);
        snapshot.EmiCollectedThisMonth.Should().Be(1_800_000m);
        snapshot.EmiOverdueAmount.Should().Be(200_000m);
        snapshot.RevenueThisMonth.Should().Be(500_000m);
        snapshot.RevenueThisQuarter.Should().Be(1_500_000m);
        snapshot.RevenueThisYear.Should().Be(6_000_000m);
        snapshot.AiPredictionsToday.Should().Be(50);
        snapshot.HighRiskApplicationsCount.Should().Be(5);
    }

    [Fact]
    public void UpdateMetrics_CalculatesCollectionEfficiency()
    {
        var snapshot = DashboardSnapshot.Create(new DateOnly(2026, 4, 1));
        var metrics = CreateSampleMetrics();

        snapshot.UpdateMetrics(metrics);

        // 1_800_000 / 2_000_000 × 100 = 90.00
        snapshot.CollectionEfficiency.Should().Be(90.00m);
    }

    [Fact]
    public void UpdateMetrics_WhenEmiExpectedIsZero_CollectionEfficiencyIsZero()
    {
        var snapshot = DashboardSnapshot.Create(new DateOnly(2026, 4, 1));
        var metrics = new DashboardMetrics(
            TotalRegisteredUsers: 10,
            TotalKycVerifiedUsers: 5,
            ApplicationsPipeline: null,
            ActiveLoansCount: 0,
            TotalDisbursedAmount: 0,
            MonthlyDisbursedAmount: 0,
            EmiExpectedThisMonth: 0, // Zero
            EmiCollectedThisMonth: 0,
            EmiOverdueAmount: 0,
            DefaultRate: 0,
            RevenueThisMonth: 0,
            RevenueThisQuarter: 0,
            RevenueThisYear: 0,
            PortfolioBreakdown: null,
            AiPredictionsToday: 0,
            HighRiskApplicationsCount: 0);

        snapshot.UpdateMetrics(metrics);

        snapshot.CollectionEfficiency.Should().Be(0m);
        snapshot.DefaultRate.Should().Be(0m);
    }

    [Fact]
    public void UpdateMetrics_WhenEmiExpectedIsZero_PreservesNonZeroDefaultRate()
    {
        var snapshot = DashboardSnapshot.Create(new DateOnly(2026, 4, 1));
        var metrics = new DashboardMetrics(
            TotalRegisteredUsers: 100,
            TotalKycVerifiedUsers: 80,
            ApplicationsPipeline: null,
            ActiveLoansCount: 50,
            TotalDisbursedAmount: 10_000_000m,
            MonthlyDisbursedAmount: 0,
            EmiExpectedThisMonth: 0, // Zero EMIs (e.g., moratorium)
            EmiCollectedThisMonth: 0,
            EmiOverdueAmount: 0,
            DefaultRate: 4.5m,       // Valid NPA rate despite zero EMI
            RevenueThisMonth: 0,
            RevenueThisQuarter: 0,
            RevenueThisYear: 0,
            PortfolioBreakdown: null,
            AiPredictionsToday: 0,
            HighRiskApplicationsCount: 3);

        snapshot.UpdateMetrics(metrics);

        snapshot.CollectionEfficiency.Should().Be(0m);
        snapshot.DefaultRate.Should().Be(4.5m);
    }

    [Fact]
    public void UpdateMetrics_RoundsMonetaryValues()
    {
        var snapshot = DashboardSnapshot.Create(new DateOnly(2026, 4, 1));
        var metrics = new DashboardMetrics(
            TotalRegisteredUsers: 1,
            TotalKycVerifiedUsers: 1,
            ApplicationsPipeline: "{}",
            ActiveLoansCount: 1,
            TotalDisbursedAmount: 100_000.125m,
            MonthlyDisbursedAmount: 10_000.999m,
            EmiExpectedThisMonth: 5_000.005m,
            EmiCollectedThisMonth: 4_500.995m,
            EmiOverdueAmount: 500.555m,
            DefaultRate: 2.5m,
            RevenueThisMonth: 1_000.125m,
            RevenueThisQuarter: 3_000.125m,
            RevenueThisYear: 12_000.125m,
            PortfolioBreakdown: "{}",
            AiPredictionsToday: 1,
            HighRiskApplicationsCount: 0);

        snapshot.UpdateMetrics(metrics);

        snapshot.TotalDisbursedAmount.Should().Be(100_000.13m);
        snapshot.MonthlyDisbursedAmount.Should().Be(10_001.00m);
        snapshot.EmiExpectedThisMonth.Should().Be(5_000.01m);
        snapshot.EmiCollectedThisMonth.Should().Be(4_501.00m);
        snapshot.EmiOverdueAmount.Should().Be(500.56m);
    }

    [Fact]
    public void UpdateMetrics_WithNullMetrics_ThrowsArgumentNullException()
    {
        var snapshot = DashboardSnapshot.Create(new DateOnly(2026, 4, 1));
        var act = () => snapshot.UpdateMetrics(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void UpdateMetrics_NullJsonFields_DefaultToEmptyJson()
    {
        var snapshot = DashboardSnapshot.Create(new DateOnly(2026, 4, 1));
        var metrics = new DashboardMetrics(
            0, 0, null, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, null, 0, 0);

        snapshot.UpdateMetrics(metrics);

        snapshot.ApplicationsPipeline.Should().Be("{}");
        snapshot.PortfolioBreakdown.Should().Be("{}");
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static DashboardMetrics CreateSampleMetrics() => new(
        TotalRegisteredUsers: 1000,
        TotalKycVerifiedUsers: 800,
        ApplicationsPipeline: "{\"submitted\":50,\"underReview\":20}",
        ActiveLoansCount: 500,
        TotalDisbursedAmount: 50_000_000m,
        MonthlyDisbursedAmount: 5_000_000m,
        EmiExpectedThisMonth: 2_000_000m,
        EmiCollectedThisMonth: 1_800_000m,
        EmiOverdueAmount: 200_000m,
        DefaultRate: 3.5m,
        RevenueThisMonth: 500_000m,
        RevenueThisQuarter: 1_500_000m,
        RevenueThisYear: 6_000_000m,
        PortfolioBreakdown: "{\"active\":{\"count\":400}}",
        AiPredictionsToday: 50,
        HighRiskApplicationsCount: 5);
}
