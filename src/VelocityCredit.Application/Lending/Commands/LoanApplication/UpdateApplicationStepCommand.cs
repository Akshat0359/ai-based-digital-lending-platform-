using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Commands.LoanApplication;

/// <summary>Auto-saves a wizard step for a Draft loan application.</summary>
public record UpdateApplicationStepCommand(
    Guid ApplicationId,
    int StepNumber,
    string StepData
) : IRequest<Result<LoanApplicationDetailDto>>;
