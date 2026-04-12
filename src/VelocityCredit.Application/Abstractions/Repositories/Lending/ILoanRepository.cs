using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Abstractions.Repositories.Lending;

/// <summary>Repository for loan data access.</summary>
public interface ILoanRepository
{
    Task<Loan?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Loads the loan with Emis, StatusHistory, and Application.</summary>
    Task<Loan?> GetByIdWithDetailsAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Loan?> GetByApplicationIdAsync(Guid applicationId, CancellationToken cancellationToken = default);

    Task<(IEnumerable<Loan> Items, int TotalCount)> GetByBorrowerIdAsync(
        Guid borrowerId, LoanStatus? status, int pageNumber, int pageSize,
        CancellationToken cancellationToken = default);

    Task<Loan> AddAsync(Loan loan, CancellationToken cancellationToken = default);
    Task UpdateAsync(Loan loan, byte[] originalRowVersion, CancellationToken cancellationToken = default);

    /// <summary>Gets the next sequence value for LoanNumber generation.</summary>
    Task<int> GetNextLoanNumberSequenceAsync(CancellationToken cancellationToken = default);
}
