using MediatR;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Queries.Loan;

/// <summary>Returns the borrower dashboard: KYC status, active loans, next EMI, and overdue summary.</summary>
public record GetDashboardSummaryQuery : IRequest<DashboardSummaryDto>;
