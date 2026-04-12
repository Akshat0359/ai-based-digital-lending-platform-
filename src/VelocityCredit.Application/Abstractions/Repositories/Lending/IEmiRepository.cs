using VelocityCredit.Domain.Entities.Lending;

namespace VelocityCredit.Application.Abstractions.Repositories.Lending;

/// <summary>Repository for EMI schedule data access.</summary>
public interface IEmiRepository
{
    Task<IEnumerable<Emi>> GetByLoanIdAsync(Guid loanId, CancellationToken cancellationToken = default);
    Task<IEnumerable<Emi>> GetOverdueAsync(DateOnly asOfDate, CancellationToken cancellationToken = default);
    Task<IEnumerable<Emi>> GetDueAsync(DateOnly asOfDate, CancellationToken cancellationToken = default);
    Task UpdateAsync(Emi emi, byte[] originalRowVersion, CancellationToken cancellationToken = default);
    Task AddRangeAsync(IEnumerable<Emi> emis, CancellationToken cancellationToken = default);
}
