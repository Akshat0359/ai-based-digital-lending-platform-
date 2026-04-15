using VelocityCredit.Domain.Common;

namespace VelocityCredit.Domain.Entities.Admin;

/// <summary>
/// Pre-computed dashboard metrics for a specific date.
/// Avoids expensive aggregation queries on every admin dashboard page load.
/// Regenerated daily by a background job, with on-demand refresh capability.
/// Only one snapshot per date (upsert pattern on same-day refresh).
/// </summary>
public class DashboardSnapshot : BaseEntity
{
    /// <summary>The date this snapshot represents (unique per date).</summary>
    public DateOnly SnapshotDate { get; private set; }

    // ── User Metrics ──────────────────────────────────────────────────────────
    public int TotalRegisteredUsers { get; private set; }
    public int TotalKycVerifiedUsers { get; private set; }

    // ── Application Pipeline (JSON) ───────────────────────────────────────────
    /// <summary>JSON: {"submitted":N,"underReview":N,"approved":N,"rejected":N,"disbursed":N}</summary>
    public string ApplicationsPipeline { get; private set; } = "{}";

    // ── Loan Portfolio ────────────────────────────────────────────────────────
    public int ActiveLoansCount { get; private set; }
    public decimal TotalDisbursedAmount { get; private set; }
    public decimal MonthlyDisbursedAmount { get; private set; }

    // ── EMI Collection ────────────────────────────────────────────────────────
    public decimal EmiExpectedThisMonth { get; private set; }
    public decimal EmiCollectedThisMonth { get; private set; }
    public decimal EmiOverdueAmount { get; private set; }

    // ── Risk ──────────────────────────────────────────────────────────────────
    /// <summary>NPA loans / Total active loans × 100.</summary>
    public decimal DefaultRate { get; private set; }

    // ── Revenue ───────────────────────────────────────────────────────────────
    public decimal RevenueThisMonth { get; private set; }
    public decimal RevenueThisQuarter { get; private set; }
    public decimal RevenueThisYear { get; private set; }

    // ── Portfolio Breakdown (JSON) ────────────────────────────────────────────
    /// <summary>JSON: {"active":{...},"overdue":{...},"npa":{...},"closed":{...}}</summary>
    public string PortfolioBreakdown { get; private set; } = "{}";

    /// <summary>EmiCollectedThisMonth / EmiExpectedThisMonth × 100.</summary>
    public decimal CollectionEfficiency { get; private set; }

    // ── AI Metrics ────────────────────────────────────────────────────────────
    public int AiPredictionsToday { get; private set; }
    public int HighRiskApplicationsCount { get; private set; }

    /// <summary>When this snapshot was computed.</summary>
    public DateTimeOffset GeneratedAt { get; private set; }

    // Private constructor for EF Core
    private DashboardSnapshot() { }

    /// <summary>Creates an empty snapshot for the given date.</summary>
    public static DashboardSnapshot Create(DateOnly snapshotDate)
    {
        return new DashboardSnapshot
        {
            SnapshotDate = snapshotDate,
            GeneratedAt = DateTimeOffset.UtcNow,
        };
    }

    /// <summary>Replaces all metric values and sets GeneratedAt = now.</summary>
    public void UpdateMetrics(DashboardMetrics metrics)
    {
        ArgumentNullException.ThrowIfNull(metrics);

        TotalRegisteredUsers = metrics.TotalRegisteredUsers;
        TotalKycVerifiedUsers = metrics.TotalKycVerifiedUsers;
        ApplicationsPipeline = metrics.ApplicationsPipeline ?? "{}";
        ActiveLoansCount = metrics.ActiveLoansCount;
        TotalDisbursedAmount = MoneyConstants.Round(metrics.TotalDisbursedAmount);
        MonthlyDisbursedAmount = MoneyConstants.Round(metrics.MonthlyDisbursedAmount);
        EmiExpectedThisMonth = MoneyConstants.Round(metrics.EmiExpectedThisMonth);
        EmiCollectedThisMonth = MoneyConstants.Round(metrics.EmiCollectedThisMonth);
        EmiOverdueAmount = MoneyConstants.Round(metrics.EmiOverdueAmount);
        DefaultRate = metrics.EmiExpectedThisMonth == 0 ? 0 : metrics.DefaultRate;
        RevenueThisMonth = MoneyConstants.Round(metrics.RevenueThisMonth);
        RevenueThisQuarter = MoneyConstants.Round(metrics.RevenueThisQuarter);
        RevenueThisYear = MoneyConstants.Round(metrics.RevenueThisYear);
        PortfolioBreakdown = metrics.PortfolioBreakdown ?? "{}";
        CollectionEfficiency = metrics.EmiExpectedThisMonth == 0
            ? 0
            : MoneyConstants.Round(
                metrics.EmiCollectedThisMonth / metrics.EmiExpectedThisMonth * 100);
        AiPredictionsToday = metrics.AiPredictionsToday;
        HighRiskApplicationsCount = metrics.HighRiskApplicationsCount;
        GeneratedAt = DateTimeOffset.UtcNow;
    }
}

/// <summary>Parameter object for updating all dashboard metrics at once.</summary>
public sealed record DashboardMetrics(
    int TotalRegisteredUsers,
    int TotalKycVerifiedUsers,
    string? ApplicationsPipeline,
    int ActiveLoansCount,
    decimal TotalDisbursedAmount,
    decimal MonthlyDisbursedAmount,
    decimal EmiExpectedThisMonth,
    decimal EmiCollectedThisMonth,
    decimal EmiOverdueAmount,
    decimal DefaultRate,
    decimal RevenueThisMonth,
    decimal RevenueThisQuarter,
    decimal RevenueThisYear,
    string? PortfolioBreakdown,
    int AiPredictionsToday,
    int HighRiskApplicationsCount);
