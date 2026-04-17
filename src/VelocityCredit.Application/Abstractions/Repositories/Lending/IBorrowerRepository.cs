using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Abstractions.Repositories.Lending;

/// <summary>Repository for borrower profile data access.</summary>
public interface IBorrowerRepository
{
    Task<Borrower?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Borrower?> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<Borrower> AddAsync(Borrower borrower, CancellationToken cancellationToken = default);
    Task UpdateAsync(Borrower borrower, byte[] originalRowVersion, CancellationToken cancellationToken = default);
    Task<bool> ExistsByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<bool> ExistsByPanNumberAsync(string panNumber, CancellationToken cancellationToken = default);
    Task<bool> ExistsByPanNumberExcludingAsync(string panNumber, Guid excludeId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Admin: returns a paged list of borrowers with optional KYC-status filter and
    /// free-text search across name / email / phone / PAN.
    /// <para>
    /// Results are sorted so that KYC submissions awaiting review surface first:
    /// rows in <c>KycStatus.Submitted</c> come before all other statuses, then
    /// rows are ordered by <c>KycSubmittedAt</c> descending (newest submissions
    /// first), with <c>CreatedAtUtc</c> descending as the final tiebreaker for
    /// rows that have never been submitted.
    /// </para>
    /// </summary>
    Task<(IEnumerable<Borrower> Items, int TotalCount)> GetAdminQueueAsync(
        KycStatus? kycStatus,
        string? search,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default);
}
