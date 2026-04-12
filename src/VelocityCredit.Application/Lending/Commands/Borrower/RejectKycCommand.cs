using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Commands.Borrower;

/// <summary>Admin: transitions borrower KYC from Submitted → Rejected with a reason.</summary>
public record RejectKycCommand(Guid BorrowerId, string RejectionReason) : IRequest<Result<BorrowerProfileDto>>;
