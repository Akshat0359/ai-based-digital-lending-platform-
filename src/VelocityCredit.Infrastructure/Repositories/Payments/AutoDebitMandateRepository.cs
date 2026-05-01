using VelocityCredit.Application.Abstractions.Repositories.Payments;
using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace VelocityCredit.Infrastructure.Repositories.Payments;

public class AutoDebitMandateRepository : BaseRepository<AutoDebitMandate>, IAutoDebitMandateRepository
{
    public AutoDebitMandateRepository(ApplicationDbContext context) : base(context) { }

    public async Task<AutoDebitMandate?> GetByLoanIdAsync(Guid loanId, CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking().FirstOrDefaultAsync(m => m.LoanId == loanId, cancellationToken);

    public async Task<AutoDebitMandate?> GetActiveMandateByLoanIdAsync(Guid loanId, CancellationToken cancellationToken = default) =>
        await DbSet.FirstOrDefaultAsync(
            m => m.LoanId == loanId && m.Status == MandateStatus.Active,
            cancellationToken);

    public async Task<AutoDebitMandate?> GetByRazorpaySubscriptionIdAsync(
        string razorpaySubscriptionId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(razorpaySubscriptionId);
        return await DbSet.FirstOrDefaultAsync(
            m => m.RazorpaySubscriptionId == razorpaySubscriptionId,
            cancellationToken);
    }

    public async Task<AutoDebitMandate?> GetLatestByLoanIdAsync(Guid loanId, CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking()
            .Where(m => m.LoanId == loanId)
            .OrderByDescending(m => m.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<AutoDebitMandate?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await DbSet.FirstOrDefaultAsync(m => m.Id == id, cancellationToken);

    public async Task<IReadOnlyList<AutoDebitMandate>> GetStuckCreatedOlderThanAsync(
        DateTime threshold, CancellationToken cancellationToken = default) =>
        await DbSet
            .Where(m => m.Status == VelocityCredit.Domain.Enums.MandateStatus.Created
                && m.CreatedAtUtc < threshold)
            .ToListAsync(cancellationToken);

    public Task<AutoDebitMandate> AddAsync(AutoDebitMandate mandate, CancellationToken cancellationToken = default)
    {
        DbSet.Add(mandate);
        return Task.FromResult(mandate);
    }

    public Task UpdateAsync(AutoDebitMandate mandate, byte[] originalRowVersion, CancellationToken cancellationToken = default)
    {
        SetOriginalRowVersion(mandate, originalRowVersion);
        DbSet.Update(mandate);
        return Task.CompletedTask;
    }
}
