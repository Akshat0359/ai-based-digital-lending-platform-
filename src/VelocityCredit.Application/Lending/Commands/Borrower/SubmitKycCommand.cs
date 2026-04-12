using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Commands.Borrower;

/// <summary>Transitions borrower KYC from Pending/Rejected → Submitted.</summary>
public record SubmitKycCommand : IRequest<Result<BorrowerProfileDto>>;
