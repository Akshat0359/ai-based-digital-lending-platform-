using VelocityCredit.Domain.Entities.Lending;

namespace VelocityCredit.Application.Abstractions.Repositories.Lending;

/// <summary>Repository for loan status history (append-only audit log).</summary>
public interface ILoanStatusHistoryRepository
{
    Task<IEnumerable<LoanStatusHistory>> GetByLoanIdAsync(Guid loanId, CancellationToken cancellationToken = default);
    Task AddAsync(LoanStatusHistory entry, CancellationToken cancellationToken = default);
}
