using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Commands.Loan;

/// <summary>
/// Borrower-initiated foreclosure of an Active loan.
/// Returns a ForeclosureQuoteDto with the total payable amount and penalty.
/// The actual closure is completed via payment processing (out of scope for this command).
/// </summary>
public record InitiateForeclosureCommand(Guid LoanId) : IRequest<Result<ForeclosureQuoteDto>>;
