using MediatR;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Queries.LoanApplication;

/// <summary>Returns full detail of a loan application. Ownership-checked for non-admin callers.</summary>
public record GetLoanApplicationByIdQuery(Guid ApplicationId, bool IsAdmin = false)
    : IRequest<LoanApplicationDetailDto?>;
