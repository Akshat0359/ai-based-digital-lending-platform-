using VelocityCredit.Application.Abstractions.Repositories.Lending;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace VelocityCredit.Infrastructure.Repositories.Lending;

/// <summary>
/// Repository for the append-only ApplicationStatusHistory audit log.
/// Does NOT extend BaseRepository because AuditLogEntity is not a BaseEntity.
/// </summary>
public class ApplicationStatusHistoryRepository : IApplicationStatusHistoryRepository
{
    private readonly ApplicationDbContext _context;

    public ApplicationStatusHistoryRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<ApplicationStatusHistory>> GetByApplicationIdAsync(
        Guid applicationId, CancellationToken cancellationToken = default) =>
        await _context.ApplicationStatusHistory
            .AsNoTracking()
            .Where(h => h.LoanApplicationId == applicationId)
            .OrderBy(h => h.ChangedAt)
            .ToListAsync(cancellationToken);

    public Task AddAsync(ApplicationStatusHistory entry, CancellationToken cancellationToken = default)
    {
        entry.CreatedAtUtc = DateTime.UtcNow;
        _context.ApplicationStatusHistory.Add(entry);
        return Task.CompletedTask;
    }
}
