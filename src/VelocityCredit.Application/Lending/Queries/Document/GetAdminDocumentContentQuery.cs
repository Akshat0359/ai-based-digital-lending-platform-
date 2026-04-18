using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Lending.Queries.Document;

/// <summary>
/// Admin-scoped query that retrieves the binary content of a document by ID.
/// The admin policy check (e.g. <c>Admin.Lending.ReviewDocuments</c>,
/// <c>Admin.Lending.ReviewKyc</c>) is enforced at the controller level.
///
/// When <paramref name="ExpectedOwnerType"/> and <paramref name="ExpectedOwnerId"/>
/// are supplied, the handler additionally verifies that the document's owner
/// matches the route context (e.g. the borrower or application specified in the
/// URL). Mismatches are reported as <em>not found</em> so an admin cannot
/// cross-scope by guessing a document ID under another route.
/// </summary>
/// <param name="DocumentId">The document identifier.</param>
/// <param name="ExpectedOwnerType">Optional owner type the document must match.</param>
/// <param name="ExpectedOwnerId">Optional owner ID the document must match.</param>
public sealed record GetAdminDocumentContentQuery(
    Guid DocumentId,
    DocumentOwnerType? ExpectedOwnerType = null,
    Guid? ExpectedOwnerId = null)
    : IRequest<Result<DocumentContentResult>>;
