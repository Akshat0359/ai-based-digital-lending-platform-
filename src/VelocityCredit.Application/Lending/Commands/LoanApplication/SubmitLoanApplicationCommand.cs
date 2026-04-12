using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Commands.LoanApplication;

/// <summary>Submits a Draft application after full validation. Transitions Draft → Submitted.</summary>
public record SubmitLoanApplicationCommand(Guid ApplicationId) : IRequest<Result<LoanApplicationDetailDto>>;
