using MediatR;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Queries.Loan;

/// <summary>Returns full loan detail including EMI schedule. Ownership-checked for non-admin callers.</summary>
public record GetLoanByIdQuery(Guid LoanId, bool IsAdmin = false) : IRequest<LoanDetailDto?>;
