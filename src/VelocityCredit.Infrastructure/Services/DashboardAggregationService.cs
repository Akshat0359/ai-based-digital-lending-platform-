using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Domain.Common;
using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Infrastructure.Persistence;
using ChartDataPoint = VelocityCredit.Application.Abstractions.ChartDataPoint;
using DateRange = VelocityCredit.Application.Abstractions.DateRange;

namespace VelocityCredit.Infrastructure.Services;

/// <summary>
/// Computes dashboard metrics and chart data via EF Core LINQ queries.
/// All reads use AsNoTracking for performance.
/// </summary>
public class DashboardAggregationService : IDashboardAggregationService
{
    private readonly ApplicationDbContext _context;
    private readonly ILogger<DashboardAggregationService> _logger;

    public DashboardAggregationService(
        ApplicationDbContext context,
        ILogger<DashboardAggregationService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<DashboardMetrics> ComputeAllMetricsAsync(
        DateOnly asOfDate, CancellationToken ct = default)
    {
        _logger.LogInformation("Computing dashboard metrics for {Date}", asOfDate);

        var asOfDateTime = asOfDate.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc);
        var monthStart = new DateTime(asOfDate.Year, asOfDate.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var quarterStart = GetQuarterStart(asOfDate);
        var yearStart = new DateTime(asOfDate.Year, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var monthStartDate = new DateOnly(asOfDate.Year, asOfDate.Month, 1);
        var monthEndDate = asOfDate;

        var userMetrics = await ComputeUserMetricsAsync(ct);
        var pipeline = await ComputeApplicationPipelineAsync(ct);
        var loanMetrics = await ComputeLoanMetricsAsync(monthStart, asOfDateTime, ct);
        var emiMetrics = await ComputeEmiMetricsAsync(monthStartDate, monthEndDate, ct);
        var revenue = await ComputeRevenueAsync(
            monthStart, quarterStart, yearStart, asOfDateTime, ct);
        var portfolioBreakdown = await ComputePortfolioBreakdownAsync(ct);
        var aiMetrics = await ComputeAiMetricsAsync(asOfDateTime, ct);

        return new DashboardMetrics(
            TotalRegisteredUsers: userMetrics.Total,
            TotalKycVerifiedUsers: userMetrics.KycVerified,
            ApplicationsPipeline: pipeline,
            ActiveLoansCount: loanMetrics.ActiveCount,
            TotalDisbursedAmount: loanMetrics.TotalDisbursed,
            MonthlyDisbursedAmount: loanMetrics.MonthlyDisbursed,
            EmiExpectedThisMonth: emiMetrics.Expected,
            EmiCollectedThisMonth: emiMetrics.Collected,
            EmiOverdueAmount: emiMetrics.Overdue,
            DefaultRate: loanMetrics.DefaultRate,
            RevenueThisMonth: revenue.Month,
            RevenueThisQuarter: revenue.Quarter,
            RevenueThisYear: revenue.Year,
            PortfolioBreakdown: portfolioBreakdown,
            AiPredictionsToday: aiMetrics.Predictions,
            HighRiskApplicationsCount: aiMetrics.HighRisk);
    }

    // ── User Metrics ──────────────────────────────────────────────────────────

    private async Task<(int Total, int KycVerified)> ComputeUserMetricsAsync(
        CancellationToken ct)
    {
        var total = await _context.Users.AsNoTracking().CountAsync(ct);
        var kycVerified = await _context.Borrowers.AsNoTracking()
            .CountAsync(b => b.KycStatus == KycStatus.Verified, ct);
        return (total, kycVerified);
    }

    // ── Application Pipeline ──────────────────────────────────────────────────

    private async Task<string> ComputeApplicationPipelineAsync(CancellationToken ct)
    {
        var counts = await _context.LoanApplications.AsNoTracking()
            .GroupBy(a => a.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        var lookup = counts.ToDictionary(c => c.Status, c => c.Count);

        int Get(ApplicationStatus s) => lookup.GetValueOrDefault(s, 0);

        var pipeline = new
        {
            submitted = Get(ApplicationStatus.Submitted),
            underReview = Get(ApplicationStatus.UnderReview),
            approved = Get(ApplicationStatus.Approved),
            rejected = Get(ApplicationStatus.Rejected),
            cancelled = Get(ApplicationStatus.Cancelled),
        };

        return System.Text.Json.JsonSerializer.Serialize(pipeline);
    }

    // ── Loan Metrics ──────────────────────────────────────────────────────────

    private async Task<(int ActiveCount, decimal TotalDisbursed, decimal MonthlyDisbursed, decimal DefaultRate)>
        ComputeLoanMetricsAsync(DateTime monthStart, DateTime asOf, CancellationToken ct)
    {
        var loans = _context.Loans.AsNoTracking();

        var activeCount = await loans.CountAsync(
            l => l.Status == LoanStatus.Active, ct);

        var totalDisbursed = await loans
            .Where(l => l.DisbursedAt != null)
            .SumAsync(l => l.DisbursedAmount, ct);

        var monthlyDisbursed = await loans
            .Where(l => l.DisbursedAt != null
                        && l.DisbursedAt >= monthStart
                        && l.DisbursedAt <= asOf)
            .SumAsync(l => l.DisbursedAmount, ct);

        var totalActive = await loans.CountAsync(
            l => l.Status == LoanStatus.Active
                 || l.Status == LoanStatus.DefaultedNPA, ct);

        var npaCount = await loans.CountAsync(
            l => l.Status == LoanStatus.DefaultedNPA, ct);

        var defaultRate = totalActive > 0
            ? MoneyConstants.Round((decimal)npaCount / totalActive * 100)
            : 0m;

        return (activeCount,
                MoneyConstants.Round(totalDisbursed),
                MoneyConstants.Round(monthlyDisbursed),
                defaultRate);
    }

    // ── EMI Metrics ───────────────────────────────────────────────────────────

    private async Task<(decimal Expected, decimal Collected, decimal Overdue)>
        ComputeEmiMetricsAsync(DateOnly monthStart, DateOnly monthEnd, CancellationToken ct)
    {
        var emis = _context.Emis.AsNoTracking();

        var expected = await emis
            .Where(e => e.DueDate >= monthStart && e.DueDate <= monthEnd)
            .SumAsync(e => e.TotalAmount, ct);

        var collected = await emis
            .Where(e => e.DueDate >= monthStart && e.DueDate <= monthEnd
                        && (e.Status == EmiStatus.Paid || e.Status == EmiStatus.PartiallyPaid))
            .SumAsync(e => e.PaidAmount, ct);

        // Filter overdue by the same month window for consistency
        var overdue = await emis
            .Where(e => e.DueDate >= monthStart && e.DueDate <= monthEnd
                        && e.Status == EmiStatus.Overdue)
            .SumAsync(e => e.TotalAmount - e.PaidAmount, ct);

        return (MoneyConstants.Round(expected),
                MoneyConstants.Round(collected),
                MoneyConstants.Round(overdue));
    }

    // ── Revenue ───────────────────────────────────────────────────────────────

    private async Task<(decimal Month, decimal Quarter, decimal Year)> ComputeRevenueAsync(
        DateTime monthStart, DateTime quarterStart, DateTime yearStart,
        DateTime asOf, CancellationToken ct)
    {
        var payments = _context.Payments.AsNoTracking()
            .Where(p => p.Status == PaymentStatus.Captured);

        var monthRevenue = await payments
            .Where(p => p.CapturedAt >= monthStart && p.CapturedAt <= asOf)
            .SumAsync(p => p.Amount, ct);

        var quarterRevenue = await payments
            .Where(p => p.CapturedAt >= quarterStart && p.CapturedAt <= asOf)
            .SumAsync(p => p.Amount, ct);

        var yearRevenue = await payments
            .Where(p => p.CapturedAt >= yearStart && p.CapturedAt <= asOf)
            .SumAsync(p => p.Amount, ct);

        return (MoneyConstants.Round(monthRevenue),
                MoneyConstants.Round(quarterRevenue),
                MoneyConstants.Round(yearRevenue));
    }

    // ── Portfolio Breakdown ───────────────────────────────────────────────────

    private async Task<string> ComputePortfolioBreakdownAsync(CancellationToken ct)
    {
        var groups = await _context.Loans.AsNoTracking()
            .GroupBy(l => l.Status)
            .Select(g => new { Status = g.Key, Count = g.Count(), Amount = g.Sum(l => l.OutstandingAmount) })
            .ToListAsync(ct);

        var breakdown = groups.ToDictionary(
            g => g.Status.ToString().ToLowerInvariant(),
            g => new { count = g.Count, amount = MoneyConstants.Round(g.Amount) });

        return System.Text.Json.JsonSerializer.Serialize(breakdown);
    }

    // ── AI Metrics ────────────────────────────────────────────────────────────

    private async Task<(int Predictions, int HighRisk)> ComputeAiMetricsAsync(
        DateTime asOf, CancellationToken ct)
    {
        var todayStart = asOf.Date;

        var predictions = await _context.CreditAssessments.AsNoTracking()
            .CountAsync(a => a.CreatedAtUtc >= todayStart && a.CreatedAtUtc <= asOf, ct);

        // Constrain high-risk count to the same date window as predictions
        var highRisk = await _context.CreditAssessments.AsNoTracking()
            .CountAsync(a => a.CreatedAtUtc >= todayStart && a.CreatedAtUtc <= asOf
                && (a.RiskLevel == RiskLevel.High || a.RiskLevel == RiskLevel.VeryHigh), ct);

        return (predictions, highRisk);
    }

    // ── Chart Endpoints ───────────────────────────────────────────────────────

    public async Task<IReadOnlyList<ChartDataPoint>> GetApplicationFunnelAsync(
        ChartPeriod period, DateRange range, CancellationToken ct = default)
    {
        var startDt = range.Start.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var endDt = range.End.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc);

        var counts = await _context.LoanApplications.AsNoTracking()
            .Where(a => a.CreatedAtUtc >= startDt && a.CreatedAtUtc <= endDt)
            .GroupBy(a => a.Status)
            .Select(g => new ChartDataPoint(g.Key.ToString(), g.Count()))
            .ToListAsync(ct);

        return counts.AsReadOnly();
    }

    public async Task<IReadOnlyList<ChartDataPoint>> GetMonthlyDisbursementAsync(
        ChartPeriod period, DateRange range, CancellationToken ct = default)
    {
        var startDt = range.Start.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var endDt = range.End.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc);

        var data = await _context.Loans.AsNoTracking()
            .Where(l => l.DisbursedAt != null && l.DisbursedAt >= startDt && l.DisbursedAt <= endDt)
            .GroupBy(l => new { l.DisbursedAt!.Value.Year, l.DisbursedAt!.Value.Month })
            .Select(g => new ChartDataPoint(
                $"{g.Key.Year}-{g.Key.Month:D2}",
                MoneyConstants.Round(g.Sum(l => l.DisbursedAmount)),
                g.Count()))
            .ToListAsync(ct);

        return data.AsReadOnly();
    }

    public async Task<IReadOnlyList<ChartDataPoint>> GetPortfolioQualityAsync(
        CancellationToken ct = default)
    {
        var data = await _context.Loans.AsNoTracking()
            .GroupBy(l => l.Status)
            .Select(g => new ChartDataPoint(
                g.Key.ToString(),
                MoneyConstants.Round(g.Sum(l => l.OutstandingAmount)),
                g.Count()))
            .ToListAsync(ct);

        return data.AsReadOnly();
    }

    public async Task<IReadOnlyList<ChartDataPoint>> GetCollectionEfficiencyAsync(
        ChartPeriod period, DateRange range, CancellationToken ct = default)
    {
        var data = await _context.Emis.AsNoTracking()
            .Where(e => e.DueDate >= range.Start && e.DueDate <= range.End)
            .GroupBy(e => new { e.DueDate.Year, e.DueDate.Month })
            .Select(g => new
            {
                Label = $"{g.Key.Year}-{g.Key.Month:D2}",
                Expected = g.Sum(e => e.TotalAmount),
                Collected = g.Sum(e => e.PaidAmount),
            })
            .ToListAsync(ct);

        return data
            .Select(d => new ChartDataPoint(
                d.Label,
                d.Expected == 0 ? 0 : MoneyConstants.Round(d.Collected / d.Expected * 100),
                MoneyConstants.Round(d.Collected),
                Category: "collection"))
            .ToList()
            .AsReadOnly();
    }

    public async Task<IReadOnlyList<ChartDataPoint>> GetRevenueBreakdownAsync(
        ChartPeriod period, DateRange range, CancellationToken ct = default)
    {
        var startDt = range.Start.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var endDt = range.End.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc);

        var data = await _context.Payments.AsNoTracking()
            .Where(p => p.Status == PaymentStatus.Captured
                        && p.CapturedAt >= startDt && p.CapturedAt <= endDt)
            .GroupBy(p => new { p.CapturedAt!.Value.Year, p.CapturedAt!.Value.Month })
            .Select(g => new ChartDataPoint(
                $"{g.Key.Year}-{g.Key.Month:D2}",
                MoneyConstants.Round(g.Sum(p => p.Amount)),
                g.Count()))
            .ToListAsync(ct);

        return data.AsReadOnly();
    }

    public async Task<IReadOnlyList<ChartDataPoint>> GetNpaTrendAsync(
        ChartPeriod period, DateRange range, CancellationToken ct = default)
    {
        // NPA trend: count of DefaultedNPA loans over time is complex to compute
        // from a point-in-time snapshot. For now, return current NPA stats.
        var npaCount = await _context.Loans.AsNoTracking()
            .CountAsync(l => l.Status == LoanStatus.DefaultedNPA, ct);

        var npaAmount = await _context.Loans.AsNoTracking()
            .Where(l => l.Status == LoanStatus.DefaultedNPA)
            .SumAsync(l => l.OutstandingAmount, ct);

        var point = new ChartDataPoint(
            "Current",
            MoneyConstants.Round(npaAmount),
            npaCount,
            Category: "npa");

        return new List<ChartDataPoint> { point }.AsReadOnly();
    }

    // ── Helpers ────────────────────────────────────────────────────────────────

    private static DateTime GetQuarterStart(DateOnly date)
    {
        var quarterMonth = ((date.Month - 1) / 3) * 3 + 1;
        return new DateTime(date.Year, quarterMonth, 1, 0, 0, 0, DateTimeKind.Utc);
    }
}
