using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Contracts.Admin;

/// <summary>
/// Main dashboard KPIs and summary statistics for the admin panel.
/// </summary>
public record DashboardStatsDto
{
    /// <summary>Total number of registered users in the system.</summary>
    public int TotalRegisteredUsers { get; init; }

    /// <summary>Total number of users who have completed KYC verification.</summary>
    public int TotalKycVerifiedUsers { get; init; }

    /// <summary>Breakdown of applications by pipeline stage.</summary>
    public ApplicationPipelineDto ApplicationsPipeline { get; init; } = null!;

    /// <summary>Number of currently active (disbursed, not closed) loans.</summary>
    public int ActiveLoansCount { get; init; }

    /// <summary>Total amount disbursed across all loans.</summary>
    public decimal TotalDisbursedAmount { get; init; }

    /// <summary>Amount disbursed in the current calendar month.</summary>
    public decimal MonthlyDisbursedAmount { get; init; }

    /// <summary>Total EMI amount expected to be collected this month.</summary>
    public decimal EmiExpectedThisMonth { get; init; }

    /// <summary>Total EMI amount actually collected this month.</summary>
    public decimal EmiCollectedThisMonth { get; init; }

    /// <summary>Total overdue EMI amount across all loans.</summary>
    public decimal EmiOverdueAmount { get; init; }

    /// <summary>Portfolio default rate as a percentage.</summary>
    public decimal DefaultRate { get; init; }

    /// <summary>Collection efficiency percentage (collected / expected).</summary>
    public decimal CollectionEfficiency { get; init; }

    /// <summary>Revenue generated this month.</summary>
    public decimal RevenueThisMonth { get; init; }

    /// <summary>Revenue generated this quarter.</summary>
    public decimal RevenueThisQuarter { get; init; }

    /// <summary>Revenue generated this year.</summary>
    public decimal RevenueThisYear { get; init; }

    /// <summary>Breakdown of the loan portfolio by status segment.</summary>
    public PortfolioBreakdownDto PortfolioBreakdown { get; init; } = null!;

    /// <summary>Number of applications flagged as high risk.</summary>
    public int HighRiskApplicationsCount { get; init; }

    /// <summary>Number of AI predictions generated today.</summary>
    public int AiPredictionsToday { get; init; }

    /// <summary>Timestamp when this snapshot was generated.</summary>
    public DateTime SnapshotGeneratedAt { get; init; }

    /// <summary>Indicates whether this data was served from cache.</summary>
    public bool IsCachedData { get; init; }
}

/// <summary>
/// Breakdown of loan applications by pipeline stage.
/// </summary>
public record ApplicationPipelineDto
{
    /// <summary>Number of submitted applications awaiting review.</summary>
    public int Submitted { get; init; }

    /// <summary>Number of applications currently under review.</summary>
    public int UnderReview { get; init; }

    /// <summary>Number of approved applications.</summary>
    public int Approved { get; init; }

    /// <summary>Number of rejected applications.</summary>
    public int Rejected { get; init; }

    /// <summary>Number of applications that have been disbursed.</summary>
    public int Disbursed { get; init; }
}

/// <summary>
/// Portfolio breakdown by loan status segment.
/// </summary>
public record PortfolioBreakdownDto
{
    /// <summary>Active loans in good standing.</summary>
    public PortfolioSegmentDto Active { get; init; } = null!;

    /// <summary>Loans with overdue payments.</summary>
    public PortfolioSegmentDto Overdue { get; init; } = null!;

    /// <summary>Non-performing assets.</summary>
    public PortfolioSegmentDto Npa { get; init; } = null!;

    /// <summary>Closed (fully repaid) loans.</summary>
    public PortfolioSegmentDto Closed { get; init; } = null!;
}

/// <summary>
/// Represents a single segment of the portfolio breakdown.
/// </summary>
public record PortfolioSegmentDto
{
    /// <summary>Number of loans in this segment.</summary>
    public int Count { get; init; }

    /// <summary>Total outstanding amount in this segment.</summary>
    public decimal Amount { get; init; }
}

/// <summary>
/// Chart data for rendering dashboard visualizations.
/// </summary>
public record ChartDataDto
{
    /// <summary>Type of chart (e.g., bar, line, pie).</summary>
    public string ChartType { get; init; } = null!;

    /// <summary>Display title for the chart.</summary>
    public string Title { get; init; } = null!;

    /// <summary>X-axis labels.</summary>
    public string[] Labels { get; init; } = [];

    /// <summary>Data series for the chart.</summary>
    public ChartDatasetDto[] Datasets { get; init; } = [];
}

/// <summary>
/// A single dataset (series) within a chart.
/// </summary>
public record ChartDatasetDto
{
    /// <summary>Display label for this dataset.</summary>
    public string Label { get; init; } = null!;

    /// <summary>Data points for this dataset.</summary>
    public decimal[] Data { get; init; } = [];

    /// <summary>Optional background color (CSS color string).</summary>
    public string? BackgroundColor { get; init; }

    /// <summary>Optional border color (CSS color string).</summary>
    public string? BorderColor { get; init; }
}

/// <summary>
/// Result of a dashboard refresh request.
/// </summary>
public record DashboardRefreshResultDto
{
    /// <summary>Whether the refresh request was accepted.</summary>
    public bool Accepted { get; init; }

    /// <summary>Timestamp of the previous refresh, if any.</summary>
    public DateTime? PreviousRefreshAt { get; init; }

    /// <summary>Estimated time when the refresh will complete.</summary>
    public DateTime EstimatedCompletionAt { get; init; }
}
