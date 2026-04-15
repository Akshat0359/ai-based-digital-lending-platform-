using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Abstractions.Repositories.Admin;

/// <summary>Repository for individual reconciliation line items.</summary>
public interface IReconciliationItemRepository
{
    Task<ReconciliationItem?> GetByIdAsync(Guid id, CancellationToken ct = default);

    Task<(IEnumerable<ReconciliationItem> Items, int TotalCount)> GetByReportIdAsync(
        Guid reportId,
        ReconciliationMatchStatus? matchStatus,
        ReconciliationResolution? resolution,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default);

    Task<IReadOnlyList<ReconciliationItem>> GetUnresolvedAsync(
        Guid? reportId, CancellationToken ct = default);

    Task<ReconciliationItem?> GetByPaymentIdAsync(
        Guid paymentId, CancellationToken ct = default);

    Task AddAsync(ReconciliationItem item, CancellationToken ct = default);

    Task AddRangeAsync(IEnumerable<ReconciliationItem> items, CancellationToken ct = default);

    Task UpdateAsync(ReconciliationItem item, byte[] rowVersion, CancellationToken ct = default);
}
