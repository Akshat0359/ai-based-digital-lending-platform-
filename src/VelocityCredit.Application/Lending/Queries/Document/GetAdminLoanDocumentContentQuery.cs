using MediatR;
using VelocityCredit.Application.Common;

namespace VelocityCredit.Application.Lending.Queries.Document;

/// <summary>
/// Admin-scoped query that streams a document attached to a <em>loan</em>'s
/// originating application. Enforces that the document actually belongs to the
/// loan in the URL route so an admin can't download arbitrary documents by
/// guessing IDs under an unrelated loan context.
/// </summary>
/// <param name="LoanId">Loan ID from the URL route.</param>
/// <param name="DocumentId">Document ID from the URL route.</param>
public sealed record GetAdminLoanDocumentContentQuery(
    Guid LoanId,
    Guid DocumentId)
    : IRequest<Result<DocumentContentResult>>;
