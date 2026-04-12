using MediatR;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Queries.Loan;

/// <summary>Returns the full EMI repayment schedule for a loan. Ownership-checked for non-admin callers.</summary>
public record GetRepaymentScheduleQuery(Guid LoanId, bool IsAdmin = false) : IRequest<List<EmiDto>?>;
