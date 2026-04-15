using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Abstractions.Repositories.Admin;

/// <summary>Repository for reconciliation report management.</summary>
public interface IReconciliationReportRepository
{
    Task<ReconciliationReport?> GetByIdAsync(Guid id, CancellationToken ct = default);

    Task<ReconciliationReport?> GetByIdWithItemsAsync(
        Guid id, int itemPage, int itemPageSize, CancellationToken ct = default);

    Task<(IEnumerable<ReconciliationReport> Items, int TotalCount)> GetPagedAsync(
        ReconciliationReportStatus? status,
        DateOnly? dateFrom,
        DateOnly? dateTo,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default);

    Task<ReconciliationReport?> GetLatestByStatusAsync(
        ReconciliationReportStatus status, CancellationToken ct = default);

    Task<IReadOnlyList<ReconciliationReport>> GetByDateRangeAsync(
        DateOnly from, DateOnly to, CancellationToken ct = default);

    Task AddAsync(ReconciliationReport report, CancellationToken ct = default);

    Task UpdateAsync(ReconciliationReport report, byte[] rowVersion, CancellationToken ct = default);
}
