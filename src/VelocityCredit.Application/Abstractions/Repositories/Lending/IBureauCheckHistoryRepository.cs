using VelocityCredit.Domain.Entities.Lending;

namespace VelocityCredit.Application.Abstractions.Repositories.Lending;

/// <summary>
/// Append-only audit repository for bureau score fetch attempts.
/// </summary>
public interface IBureauCheckHistoryRepository
{
    /// <summary>Enqueues a new history row for insert on the next <c>SaveChangesAsync</c>.</summary>
    Task AddAsync(BureauCheckHistory entry, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the most recent N rows for a borrower, newest first. Used by
    /// the admin history endpoint.
    /// </summary>
    Task<IReadOnlyList<BureauCheckHistory>> GetRecentByBorrowerIdAsync(
        Guid borrowerId,
        int take,
        CancellationToken cancellationToken = default);
}
