using VelocityCredit.Domain.Entities.Payments;

namespace VelocityCredit.Application.Abstractions.Repositories.Payments;

/// <summary>Repository for auto-debit mandate data access.</summary>
public interface IAutoDebitMandateRepository
{
    Task<AutoDebitMandate?> GetByLoanIdAsync(Guid loanId, CancellationToken cancellationToken = default);
    Task<AutoDebitMandate?> GetActiveMandateByLoanIdAsync(Guid loanId, CancellationToken cancellationToken = default);
    Task<AutoDebitMandate?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<AutoDebitMandate> AddAsync(AutoDebitMandate mandate, CancellationToken cancellationToken = default);
    Task UpdateAsync(AutoDebitMandate mandate, byte[] originalRowVersion, CancellationToken cancellationToken = default);
}
