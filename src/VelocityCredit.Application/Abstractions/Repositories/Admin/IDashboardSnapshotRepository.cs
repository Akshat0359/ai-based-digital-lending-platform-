using VelocityCredit.Domain.Entities.Admin;

namespace VelocityCredit.Application.Abstractions.Repositories.Admin;

/// <summary>Repository for pre-computed dashboard metric snapshots.</summary>
public interface IDashboardSnapshotRepository
{
    /// <summary>Gets the most recent snapshot (ordered by SnapshotDate DESC).</summary>
    Task<DashboardSnapshot?> GetLatestAsync(CancellationToken ct = default);

    /// <summary>Gets the snapshot for a specific date.</summary>
    Task<DashboardSnapshot?> GetByDateAsync(DateOnly date, CancellationToken ct = default);

    /// <summary>Inserts or updates a snapshot (upsert by SnapshotDate).</summary>
    Task UpsertAsync(DashboardSnapshot snapshot, CancellationToken ct = default);
}
