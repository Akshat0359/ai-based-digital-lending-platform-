using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Commands.LoanApplication;

/// <summary>Cancels an application (borrower-initiated). Allowed from Draft, Submitted, Approved.</summary>
public record CancelLoanApplicationCommand(
    Guid ApplicationId,
    string? CancellationReason
) : IRequest<Result<LoanApplicationDetailDto>>;
