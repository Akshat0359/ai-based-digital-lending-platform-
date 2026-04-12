using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Commands.Document;

/// <summary>Admin: rejects a document with a mandatory rejection reason.</summary>
public record RejectDocumentCommand(Guid DocumentId, string RejectionReason) : IRequest<Result<DocumentDto>>;
