using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Commands.Loan;

/// <summary>
/// Admin/System: creates a Loan entity from an Approved application and generates the full EMI schedule.
/// Runs in a database transaction — must use ExecuteWithRetryAsync.
/// </summary>
public record CreateLoanFromApplicationCommand(Guid ApplicationId) : IRequest<Result<LoanDetailDto>>;
