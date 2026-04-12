using VelocityCredit.Application.Abstractions.Repositories.Lending;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace VelocityCredit.Infrastructure.Repositories.Lending;

public class DocumentRepository : BaseRepository<Document>, IDocumentRepository
{
    public DocumentRepository(ApplicationDbContext context) : base(context) { }

    public async Task<Document?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await DbSet.FirstOrDefaultAsync(d => d.Id == id, cancellationToken);

    public async Task<IEnumerable<Document>> GetByOwnerAsync(
        Guid ownerId, DocumentOwnerType ownerType, CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking()
            .Where(d => d.OwnerId == ownerId && d.OwnerType == ownerType)
            .OrderByDescending(d => d.CreatedAtUtc)
            .ToListAsync(cancellationToken);

    public async Task<Document?> GetByOwnerAndTypeAsync(
        Guid ownerId, DocumentOwnerType ownerType, DocumentType documentType,
        CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking()
            .Where(d => d.OwnerId == ownerId && d.OwnerType == ownerType && d.DocumentType == documentType)
            .OrderByDescending(d => d.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<Document> AddAsync(Document document, CancellationToken cancellationToken = default)
    {
        DbSet.Add(document);
        return Task.FromResult(document);
    }

    public Task UpdateAsync(Document document, byte[] originalRowVersion, CancellationToken cancellationToken = default)
    {
        SetOriginalRowVersion(document, originalRowVersion);
        DbSet.Update(document);
        return Task.CompletedTask;
    }

    public Task DeleteAsync(Document document, CancellationToken cancellationToken = default)
    {
        SoftDelete(document);
        return Task.CompletedTask;
    }
}
