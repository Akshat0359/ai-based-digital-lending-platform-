using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Queries.Document;

/// <summary>
/// Admin-scoped query returning all documents owned by a given borrower
/// (KYC documents — OwnerType = Borrower). Ordered newest-first.
/// </summary>
/// <param name="BorrowerId">The borrower identifier.</param>
public sealed record GetBorrowerDocumentsQuery(Guid BorrowerId)
    : IRequest<Result<IReadOnlyList<DocumentDto>>>;
