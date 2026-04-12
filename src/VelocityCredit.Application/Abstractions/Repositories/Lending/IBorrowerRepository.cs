using VelocityCredit.Domain.Entities.Lending;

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
}
