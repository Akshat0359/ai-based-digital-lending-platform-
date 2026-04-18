using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Queries.Document;

/// <summary>
/// Borrower-scoped query that returns metadata for a document owned by the
/// currently authenticated user. Enforces the same ownership rules as
/// <see cref="GetMyDocumentContentQuery"/>.
/// </summary>
/// <param name="DocumentId">The document identifier.</param>
public sealed record GetMyDocumentMetadataQuery(Guid DocumentId)
    : IRequest<Result<DocumentDto>>;
