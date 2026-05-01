using Microsoft.EntityFrameworkCore;
using VelocityCredit.Application.Abstractions.Repositories.Admin;
using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Infrastructure.Persistence;

namespace VelocityCredit.Infrastructure.Repositories.Admin;

/// <summary>EF Core implementation of <see cref="IMerchantFundingLedgerRepository"/>. Phase 02 §16.1.</summary>
public class MerchantFundingLedgerRepository
    : BaseRepository<MerchantFundingLedger>, IMerchantFundingLedgerRepository
{
    public MerchantFundingLedgerRepository(ApplicationDbContext context) : base(context) { }

    public async Task<MerchantFundingLedger> AddAsync(MerchantFundingLedger row, CancellationToken ct = default)
    {
        await DbSet.AddAsync(row, ct);
        return row;
    }

    public async Task<MerchantFundingLedger?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        await DbSet.FirstOrDefaultAsync(x => x.Id == id, ct);

    public async Task<MerchantFundingLedger?> GetByReferenceAsync(
        string source, string referenceId, CancellationToken ct = default) =>
        await DbSet.FirstOrDefaultAsync(
            x => x.Source == source && x.ReferenceId == referenceId, ct);

    public async Task<decimal?> GetLatestBalanceAsync(CancellationToken ct = default) =>
        await DbSet.AsNoTracking()
            .Where(x => x.BalanceAfter != null)
            .OrderByDescending(x => x.OccurredAt)
            .Select(x => x.BalanceAfter)
            .FirstOrDefaultAsync(ct);

    public async Task<(IReadOnlyList<MerchantFundingLedger> Items, int TotalCount)> ListAsync(
        FundingDirection? direction,
        DateTime? occurredFrom,
        DateTime? occurredTo,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default)
    {
        var query = DbSet.AsNoTracking();
        if (direction.HasValue)
            query = query.Where(x => x.Direction == direction.Value);
        if (occurredFrom.HasValue)
            query = query.Where(x => x.OccurredAt >= occurredFrom.Value);
        if (occurredTo.HasValue)
            query = query.Where(x => x.OccurredAt <= occurredTo.Value);

        var totalCount = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(x => x.OccurredAt)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<decimal> SumAmountAsync(
        FundingDirection? direction,
        DateTime occurredFrom,
        DateTime occurredTo,
        CancellationToken ct = default)
    {
        var query = DbSet.AsNoTracking()
            .Where(x => x.OccurredAt >= occurredFrom && x.OccurredAt <= occurredTo);
        if (direction.HasValue)
            query = query.Where(x => x.Direction == direction.Value);

        // SumAsync over an empty sequence on EF Core 8+ correctly returns 0
        // (it projects to a nullable and coalesces). The defensive cast keeps
        // the implementation provider-agnostic in case of in-memory tests.
        return await query.Select(x => (decimal?)x.Amount).SumAsync(ct) ?? 0m;
    }
}
