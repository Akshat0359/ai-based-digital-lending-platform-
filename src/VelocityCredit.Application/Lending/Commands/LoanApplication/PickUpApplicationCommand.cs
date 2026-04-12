using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Commands.LoanApplication;

/// <summary>Admin: picks up a Submitted application for review. Transitions Submitted → UnderReview.</summary>
public record PickUpApplicationCommand(Guid ApplicationId) : IRequest<Result<LoanApplicationDetailDto>>;
