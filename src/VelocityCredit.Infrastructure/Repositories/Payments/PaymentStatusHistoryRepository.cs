using VelocityCredit.Application.Abstractions.Repositories.Payments;
using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace VelocityCredit.Infrastructure.Repositories.Payments;

/// <summary>
/// Repository for payment status history entries.
/// PaymentStatusHistory extends AuditLogEntity (not BaseEntity),
/// so this class does not use BaseRepository&lt;T&gt;.
/// </summary>
public class PaymentStatusHistoryRepository : IPaymentStatusHistoryRepository
{
    private readonly ApplicationDbContext _context;

    public PaymentStatusHistoryRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<PaymentStatusHistory>> GetByPaymentIdAsync(
        Guid paymentId, CancellationToken cancellationToken = default) =>
        await _context.Set<PaymentStatusHistory>()
            .AsNoTracking()
            .Where(h => h.PaymentId == paymentId)
            .OrderBy(h => h.ChangedAt)
            .ToListAsync(cancellationToken);

    public Task<PaymentStatusHistory> AddAsync(PaymentStatusHistory entry, CancellationToken cancellationToken = default)
    {
        _context.Set<PaymentStatusHistory>().Add(entry);
        return Task.FromResult(entry);
    }
}
