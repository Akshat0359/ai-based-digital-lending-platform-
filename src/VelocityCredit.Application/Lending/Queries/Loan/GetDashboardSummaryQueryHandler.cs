using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Lending.Queries.Loan;

/// <summary>
/// Builds the borrower dashboard summary:
/// - KYC status
/// - Active loan count + total outstanding
/// - Next EMI due (earliest upcoming)
/// - Overdue EMI count + total amount
/// - 5 most recent applications
/// </summary>
public class GetDashboardSummaryQueryHandler
    : BaseCommandHandler, IRequestHandler<GetDashboardSummaryQuery, DashboardSummaryDto>
{
    private readonly IUnitOfWork _unitOfWork;

    public GetDashboardSummaryQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<GetDashboardSummaryQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<DashboardSummaryDto> Handle(
        GetDashboardSummaryQuery request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId("get dashboard summary");

        var borrower = await _unitOfWork.Borrowers.GetByUserIdAsync(userId, cancellationToken);
        if (borrower is null)
        {
            return new DashboardSummaryDto
            {
                KycStatus = new KycStatusSummary { Status = KycStatus.Pending },
            };
        }

        // ── Active loans ──────────────────────────────────────────────────────
        var (activeLoans, activeCount) = await _unitOfWork.Loans.GetByBorrowerIdAsync(
            borrower.Id, LoanStatus.Active, 1, 100, cancellationToken);

        decimal totalOutstanding = activeLoans.Sum(l => l.OutstandingAmount);

        // ── Next EMI (earliest upcoming across all active loans) ──────────────
        NextEmiSummary? nextEmi = null;
        var allUpcomingEmis = activeLoans
            .SelectMany(l => l.Emis
                .Where(e => e.Status == EmiStatus.Upcoming)
                .Select(e => (Loan: l, Emi: e)))
            .OrderBy(x => x.Emi.DueDate)
            .FirstOrDefault();

        if (allUpcomingEmis.Emi is not null)
        {
            nextEmi = new NextEmiSummary
            {
                LoanId = allUpcomingEmis.Loan.Id,
                LoanNumber = allUpcomingEmis.Loan.LoanNumber,
                DueDate = allUpcomingEmis.Emi.DueDate,
                Amount = allUpcomingEmis.Emi.TotalAmount
            };
        }

        // ── Overdue summary ───────────────────────────────────────────────────
        var overdueEmis = activeLoans
            .SelectMany(l => l.Emis.Where(e => e.Status == EmiStatus.Overdue))
            .ToList();

        var overdueSummary = new OverdueSummary
        {
            EmiCount = overdueEmis.Count,
            TotalAmount = overdueEmis.Sum(e => e.TotalAmount + e.LateFee)
        };

        // ── Recent applications (last 5) ──────────────────────────────────────
        var (recentApps, _) = await _unitOfWork.LoanApplications.GetByBorrowerIdAsync(
            borrower.Id, null, 1, 5, cancellationToken);

        return new DashboardSummaryDto
        {
            KycStatus = new KycStatusSummary
            {
                Status = borrower.KycStatus,
                RejectionReason = borrower.KycRejectionReason
            },
            ActiveLoans = new ActiveLoansSummary
            {
                Count = activeCount,
                TotalOutstanding = totalOutstanding
            },
            NextEmi = nextEmi,
            Overdue = overdueSummary,
            RecentApplications = [.. recentApps.Select(a => a.ToSummaryDto())]
        };
    }
}
