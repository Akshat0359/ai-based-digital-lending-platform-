using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Commands.Borrower;

/// <summary>Admin: transitions borrower KYC from Submitted → Verified.</summary>
public record VerifyKycCommand(Guid BorrowerId) : IRequest<Result<BorrowerProfileDto>>;
