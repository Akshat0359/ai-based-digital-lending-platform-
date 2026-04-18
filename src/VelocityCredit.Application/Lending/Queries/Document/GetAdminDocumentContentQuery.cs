using MediatR;
using VelocityCredit.Application.Common;

namespace VelocityCredit.Application.Lending.Queries.Document;

/// <summary>
/// Admin-scoped query that retrieves the binary content of a document by ID.
/// Ownership is not enforced here — callers MUST enforce the correct admin
/// policy (e.g. <c>Admin.Lending.ReviewDocuments</c> or
/// <c>Admin.Lending.ReviewKyc</c>) at the controller level.
/// </summary>
/// <param name="DocumentId">The document identifier.</param>
public sealed record GetAdminDocumentContentQuery(Guid DocumentId)
    : IRequest<Result<DocumentContentResult>>;
