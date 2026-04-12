using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Commands.LoanApplication;

/// <summary>Creates a new loan application in Draft status for the current borrower.</summary>
public record CreateLoanApplicationCommand(
    Guid LoanProductId,
    decimal RequestedAmount,
    int RequestedTenureMonths,
    string Purpose
) : IRequest<Result<LoanApplicationDetailDto>>;
