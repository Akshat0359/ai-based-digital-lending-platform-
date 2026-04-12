using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Lending.Commands.Document;

/// <summary>
/// Uploads a document for a loan application or borrower profile.
/// The stream is validated via magic bytes (not Content-Type header) before storage.
/// </summary>
public record UploadDocumentCommand(
    Guid OwnerId,
    DocumentOwnerType OwnerType,
    DocumentType DocumentType,
    string FileName,
    string ContentType,
    Stream FileStream,
    long FileSizeBytes
) : IRequest<Result<DocumentDto>>;
