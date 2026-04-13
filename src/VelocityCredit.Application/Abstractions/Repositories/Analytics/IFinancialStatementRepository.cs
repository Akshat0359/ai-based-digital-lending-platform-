using VelocityCredit.Domain.Entities.Analytics;

namespace VelocityCredit.Application.Abstractions.Repositories.Analytics;

/// <summary>Repository for financial statement data access.</summary>
public interface IFinancialStatementRepository
{
    Task<FinancialStatement?> GetByTransactionLogIdAsync(Guid logId, CancellationToken cancellationToken = default);
    Task<IEnumerable<FinancialStatement>> GetByBorrowerIdAsync(Guid borrowerId, CancellationToken cancellationToken = default);
    Task<FinancialStatement> AddAsync(FinancialStatement statement, CancellationToken cancellationToken = default);
    Task UpdateAsync(FinancialStatement statement, byte[] originalRowVersion, CancellationToken cancellationToken = default);
}
