using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Queries.Borrower;

/// <summary>
/// Admin: retrieves a borrower profile by its ID, regardless of which user it belongs to.
/// Returns Failure("Borrower not found") when the ID does not exist.
/// </summary>
public record GetAdminBorrowerByIdQuery(Guid BorrowerId)
    : IRequest<Result<BorrowerProfileDto>>;
