using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Abstractions.Repositories.Lending;

/// <summary>Repository for document data access.</summary>
public interface IDocumentRepository
{
    Task<Document?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IEnumerable<Document>> GetByOwnerAsync(Guid ownerId, DocumentOwnerType ownerType, CancellationToken cancellationToken = default);
    Task<Document?> GetByOwnerAndTypeAsync(Guid ownerId, DocumentOwnerType ownerType, DocumentType documentType, CancellationToken cancellationToken = default);
    Task<Document> AddAsync(Document document, CancellationToken cancellationToken = default);
    Task UpdateAsync(Document document, byte[] originalRowVersion, CancellationToken cancellationToken = default);
    Task DeleteAsync(Document document, CancellationToken cancellationToken = default);
}
