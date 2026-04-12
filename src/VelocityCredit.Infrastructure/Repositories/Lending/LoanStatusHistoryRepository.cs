using VelocityCredit.Application.Abstractions.Repositories.Lending;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace VelocityCredit.Infrastructure.Repositories.Lending;

/// <summary>
/// Repository for the append-only LoanStatusHistory audit log.
/// Does NOT extend BaseRepository because AuditLogEntity is not a BaseEntity.
/// </summary>
public class LoanStatusHistoryRepository : ILoanStatusHistoryRepository
{
    private readonly ApplicationDbContext _context;

    public LoanStatusHistoryRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<LoanStatusHistory>> GetByLoanIdAsync(
        Guid loanId, CancellationToken cancellationToken = default) =>
        await _context.LoanStatusHistory
            .AsNoTracking()
            .Where(h => h.LoanId == loanId)
            .OrderBy(h => h.ChangedAt)
            .ToListAsync(cancellationToken);

    public Task AddAsync(LoanStatusHistory entry, CancellationToken cancellationToken = default)
    {
        entry.CreatedAtUtc = DateTime.UtcNow;
        _context.LoanStatusHistory.Add(entry);
        return Task.CompletedTask;
    }
}
