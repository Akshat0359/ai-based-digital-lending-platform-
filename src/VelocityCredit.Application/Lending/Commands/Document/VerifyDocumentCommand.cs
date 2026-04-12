using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Commands.Document;

/// <summary>Admin: marks a document as verified.</summary>
public record VerifyDocumentCommand(Guid DocumentId) : IRequest<Result<DocumentDto>>;
