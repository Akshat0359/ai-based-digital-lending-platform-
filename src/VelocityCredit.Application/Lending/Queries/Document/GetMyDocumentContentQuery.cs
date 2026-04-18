using MediatR;
using VelocityCredit.Application.Common;

namespace VelocityCredit.Application.Lending.Queries.Document;

/// <summary>
/// Borrower-scoped query to retrieve the binary content of a document the
/// current user owns. The handler enforces that the document belongs to
/// the authenticated user (via borrower profile or loan application),
/// returning a failure result otherwise.
/// </summary>
/// <param name="DocumentId">The document identifier.</param>
public sealed record GetMyDocumentContentQuery(Guid DocumentId)
    : IRequest<Result<DocumentContentResult>>;
