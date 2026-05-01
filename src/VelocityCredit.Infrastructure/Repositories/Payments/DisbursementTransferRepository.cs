using VelocityCredit.Application.Abstractions.Repositories.Payments;
using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace VelocityCredit.Infrastructure.Repositories.Payments;

public class DisbursementTransferRepository : BaseRepository<DisbursementTransfer>, IDisbursementTransferRepository
{
    public DisbursementTransferRepository(ApplicationDbContext context) : base(context) { }

    public async Task<DisbursementTransfer?> GetByLoanIdAsync(Guid loanId, CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking().FirstOrDefaultAsync(t => t.LoanId == loanId, cancellationToken);

    public async Task<DisbursementTransfer?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await DbSet.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

    public async Task<DisbursementTransfer?> GetByRazorpayTransferIdAsync(
        string razorpayTransferId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(razorpayTransferId);
        return await DbSet.FirstOrDefaultAsync(
            t => t.RazorpayTransferId == razorpayTransferId, cancellationToken);
    }

    public async Task<IEnumerable<DisbursementTransfer>> GetPendingTransfersAsync(CancellationToken cancellationToken = default) =>
        await DbSet
            .Where(t => t.Status == DisbursementStatus.Processing)
            .ToListAsync(cancellationToken);

    public Task<DisbursementTransfer> AddAsync(DisbursementTransfer transfer, CancellationToken cancellationToken = default)
    {
        DbSet.Add(transfer);
        return Task.FromResult(transfer);
    }

    public Task UpdateAsync(DisbursementTransfer transfer, byte[] originalRowVersion, CancellationToken cancellationToken = default)
    {
        SetOriginalRowVersion(transfer, originalRowVersion);
        DbSet.Update(transfer);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public async Task<int> GetFailedCountSinceAsync(DateTimeOffset since, CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking()
            .CountAsync(t => t.Status == DisbursementStatus.Failed
                && (t.ModifiedAtUtc ?? t.CreatedAtUtc) >= since.UtcDateTime, cancellationToken);
}
