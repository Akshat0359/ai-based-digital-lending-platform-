using VelocityCredit.Application.Abstractions.Repositories.Payments;
using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace VelocityCredit.Infrastructure.Repositories.Payments;

public class PaymentRepository : BaseRepository<Payment>, IPaymentRepository
{
    public PaymentRepository(ApplicationDbContext context) : base(context) { }

    public async Task<Payment?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await DbSet.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public async Task<Payment?> GetByIdWithHistoryAsync(Guid id, CancellationToken cancellationToken = default) =>
        await DbSet
            .Include(p => p.StatusHistory.OrderBy(h => h.ChangedAt))
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public async Task<Payment?> GetByRazorpayOrderIdAsync(string orderId, CancellationToken cancellationToken = default) =>
        await DbSet.FirstOrDefaultAsync(p => p.RazorpayOrderId == orderId, cancellationToken);

    public async Task<Payment?> GetByRazorpayPaymentIdAsync(string paymentId, CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking().FirstOrDefaultAsync(p => p.RazorpayPaymentId == paymentId, cancellationToken);

    public async Task<Payment?> GetByReceiptAsync(string receipt, CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking().FirstOrDefaultAsync(p => p.Receipt == receipt, cancellationToken);

    public async Task<(IEnumerable<Payment> Items, int TotalCount)> GetByBorrowerIdAsync(
        Guid borrowerId, Guid? loanId, PaymentStatus? status, int pageNumber, int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = DbSet.AsNoTracking().Where(p => p.BorrowerId == borrowerId);

        if (loanId.HasValue)
            query = query.Where(p => p.LoanId == loanId.Value);
        if (status.HasValue)
            query = query.Where(p => p.Status == status.Value);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(p => p.InitiatedAt)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<(IEnumerable<Payment> Items, int TotalCount)> GetByLoanIdAsync(
        Guid loanId, int pageNumber, int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = DbSet.AsNoTracking().Where(p => p.LoanId == loanId);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(p => p.InitiatedAt)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<(IReadOnlyList<Payment> Items, int TotalCount)> GetByLoanIdAndTypeAsync(
        Guid loanId,
        PaymentType paymentType,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (pageNumber < 1) pageNumber = 1;
        pageSize = pageSize switch
        {
            < 1 => 25,
            > 200 => 200,
            _ => pageSize,
        };

        var query = DbSet.AsNoTracking()
            .Where(p => p.LoanId == loanId && p.PaymentType == paymentType);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            // Newest first — captured charges sort by CapturedAt; in-flight ones
            // fall back to InitiatedAt so they remain visible at the top.
            .OrderByDescending(p => p.CapturedAt ?? p.InitiatedAt)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public Task<Payment> AddAsync(Payment payment, CancellationToken cancellationToken = default)
    {
        DbSet.Add(payment);
        return Task.FromResult(payment);
    }

    public Task UpdateAsync(Payment payment, byte[] originalRowVersion, CancellationToken cancellationToken = default)
    {
        SetOriginalRowVersion(payment, originalRowVersion);
        DbSet.Update(payment);
        return Task.CompletedTask;
    }

    public async Task<int> GetNextPaymentNumberSequenceAsync(CancellationToken cancellationToken = default)
    {
        var result = await Context.Database
            .SqlQueryRaw<int>("SELECT NEXT VALUE FOR dbo.PaymentNumberSeq")
            .ToListAsync(cancellationToken);

        return result[0];
    }

    public async Task<IEnumerable<Payment>> GetStalePaymentsAsync(TimeSpan olderThan, CancellationToken cancellationToken = default)
    {
        var cutoff = DateTime.UtcNow - olderThan;
        return await DbSet
            .Where(p => p.Status == PaymentStatus.Initiated && p.InitiatedAt < cutoff)
            .ToListAsync(cancellationToken);
    }

    public async Task<int> CountByStatusBeforeAsync(PaymentStatus status, DateTime initiatedBefore, CancellationToken cancellationToken = default) =>
        await DbSet.CountAsync(p => p.Status == status && p.InitiatedAt < initiatedBefore, cancellationToken);

    public async Task<IReadOnlyList<Payment>> GetCapturedInRangeAsync(
        DateTime from, DateTime to, CancellationToken cancellationToken = default) =>
        await DbSet
            .AsNoTracking()
            .Where(p =>
                (p.Status == PaymentStatus.Captured
                 || p.Status == PaymentStatus.Refunded
                 || p.Status == PaymentStatus.PartiallyRefunded)
                && p.CapturedAt != null
                && p.CapturedAt >= from
                && p.CapturedAt <= to)
            .OrderBy(p => p.CapturedAt)
            .ToListAsync(cancellationToken);
}
