using Microsoft.EntityFrameworkCore;
using VelocityCredit.Application.Abstractions.Repositories.Payments;
using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Infrastructure.Persistence;

namespace VelocityCredit.Infrastructure.Repositories.Payments;

public class DisputeRepository : BaseRepository<Dispute>, IDisputeRepository
{
    public DisputeRepository(ApplicationDbContext context) : base(context) { }

    public async Task<Dispute?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await DbSet.FirstOrDefaultAsync(d => d.Id == id, cancellationToken);

    public async Task<Dispute?> GetByRazorpayDisputeIdAsync(
        string razorpayDisputeId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(razorpayDisputeId);
        return await DbSet.FirstOrDefaultAsync(
            d => d.RazorpayDisputeId == razorpayDisputeId, cancellationToken);
    }

    public async Task<IReadOnlyList<Dispute>> GetByPaymentIdAsync(
        Guid paymentId, CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking()
            .Where(d => d.PaymentId == paymentId)
            .OrderBy(d => d.RaisedAt)
            .ToListAsync(cancellationToken);

    public async Task<(IReadOnlyList<Dispute> Items, int TotalCount)> ListAsync(
        DisputeStatus? status,
        DateTime? raisedFrom,
        DateTime? raisedTo,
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

        IQueryable<Dispute> query = DbSet.AsNoTracking();

        if (status.HasValue)
            query = query.Where(d => d.Status == status.Value);
        if (raisedFrom.HasValue)
            query = query.Where(d => d.RaisedAt >= raisedFrom.Value);
        if (raisedTo.HasValue)
            query = query.Where(d => d.RaisedAt <= raisedTo.Value);

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(d => d.RaisedAt)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, total);
    }

    public Task<Dispute> AddAsync(Dispute dispute, CancellationToken cancellationToken = default)
    {
        DbSet.Add(dispute);
        return Task.FromResult(dispute);
    }

    public Task UpdateAsync(Dispute dispute, byte[] originalRowVersion, CancellationToken cancellationToken = default)
    {
        SetOriginalRowVersion(dispute, originalRowVersion);
        DbSet.Update(dispute);
        return Task.CompletedTask;
    }
}
