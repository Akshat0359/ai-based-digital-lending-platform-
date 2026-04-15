namespace VelocityCredit.Domain.Enums;

/// <summary>Identifies the specific dashboard chart being requested.</summary>
public enum DashboardChartMetric
{
    /// <summary>Application status funnel (bar chart).</summary>
    ApplicationFunnel = 0,

    /// <summary>Monthly disbursement volume over time (line chart).</summary>
    MonthlyDisbursement = 1,

    /// <summary>Portfolio quality breakdown (pie chart).</summary>
    PortfolioQuality = 2,

    /// <summary>Collection efficiency trend over time (line chart).</summary>
    CollectionEfficiency = 3,

    /// <summary>Revenue breakdown by period (bar/line chart).</summary>
    RevenueBreakdown = 4,

    /// <summary>NPA rate trend over time (line chart).</summary>
    NpaTrend = 5,
}
