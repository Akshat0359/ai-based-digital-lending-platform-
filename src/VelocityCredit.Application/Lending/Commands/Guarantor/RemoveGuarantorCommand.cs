using MediatR;
using VelocityCredit.Application.Common;

namespace VelocityCredit.Application.Lending.Commands.Guarantor;

/// <summary>Removes a guarantor from a Draft loan application. Borrower-only operation.</summary>
public record RemoveGuarantorCommand(Guid GuarantorId) : IRequest<Result<bool>>;
