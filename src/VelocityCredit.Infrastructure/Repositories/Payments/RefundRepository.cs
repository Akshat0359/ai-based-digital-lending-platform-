using Microsoft.EntityFrameworkCore;
using VelocityCredit.Application.Abstractions.Repositories.Payments;
using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Infrastructure.Persistence;

namespace VelocityCredit.Infrastructure.Repositories.Payments;

public class RefundRepository : BaseRepository<Refund>, IRefundRepository
{
    public RefundRepository(ApplicationDbContext context) : base(context) { }

    public async Task<Refund?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await DbSet.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

    public async Task<Refund?> GetByRazorpayRefundIdAsync(
        string razorpayRefundId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(razorpayRefundId);
        return await DbSet.FirstOrDefaultAsync(
            r => r.RazorpayRefundId == razorpayRefundId, cancellationToken);
    }

    public async Task<IReadOnlyList<Refund>> GetByPaymentIdAsync(
        Guid paymentId, CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking()
            .Where(r => r.PaymentId == paymentId)
            .OrderBy(r => r.InitiatedAt)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Refund>> GetPendingOlderThanAsync(
        DateTime threshold, CancellationToken cancellationToken = default) =>
        await DbSet
            .Where(r => r.Status == RefundStatus.Pending && r.InitiatedAt < threshold)
            .ToListAsync(cancellationToken);

    public async Task<(IReadOnlyList<Refund> Items, int TotalCount)> ListAsync(
        RefundStatus? status,
        DateTime? initiatedFrom,
        DateTime? initiatedTo,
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

        IQueryable<Refund> query = DbSet.AsNoTracking();

        if (status.HasValue)
            query = query.Where(r => r.Status == status.Value);
        if (initiatedFrom.HasValue)
            query = query.Where(r => r.InitiatedAt >= initiatedFrom.Value);
        if (initiatedTo.HasValue)
            query = query.Where(r => r.InitiatedAt <= initiatedTo.Value);

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(r => r.InitiatedAt)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, total);
    }

    public Task<Refund> AddAsync(Refund refund, CancellationToken cancellationToken = default)
    {
        DbSet.Add(refund);
        return Task.FromResult(refund);
    }

    public Task UpdateAsync(Refund refund, byte[] originalRowVersion, CancellationToken cancellationToken = default)
    {
        SetOriginalRowVersion(refund, originalRowVersion);
        DbSet.Update(refund);
        return Task.CompletedTask;
    }
}
