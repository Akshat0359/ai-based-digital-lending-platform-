using VelocityCredit.Domain.Entities.AI;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Abstractions.Repositories.AI;

/// <summary>Repository for anomaly alert data access.</summary>
public interface IAnomalyAlertRepository
{
    Task<AnomalyAlert?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<List<AnomalyAlert>> GetByBorrowerIdAsync(
        Guid borrowerId, AlertStatus? statusFilter, int page, int pageSize,
        CancellationToken cancellationToken = default);

    Task<int> GetActiveCountByBorrowerIdAsync(
        Guid borrowerId, CancellationToken cancellationToken = default);

    Task<AnomalyAlert> AddAsync(
        AnomalyAlert alert, CancellationToken cancellationToken = default);

    Task AddRangeAsync(
        IEnumerable<AnomalyAlert> alerts, CancellationToken cancellationToken = default);

    Task UpdateAsync(AnomalyAlert alert, CancellationToken cancellationToken = default);

    /// <summary>Returns the count of alerts that are not dismissed.</summary>
    Task<int> GetTotalActiveCountAsync(CancellationToken cancellationToken = default);

    /// <summary>Returns counts grouped by severity for active (non-dismissed) alerts.</summary>
    Task<(int High, int Medium, int Low)> GetActiveCountsBySeverityAsync(
        CancellationToken cancellationToken = default);
}
