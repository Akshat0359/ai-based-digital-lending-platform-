using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Abstractions.Repositories.Lending;

/// <summary>Repository for loan application data access.</summary>
public interface ILoanApplicationRepository
{
    Task<LoanApplication?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Loads the application with Documents, Guarantors, Borrower, and LoanProduct.</summary>
    Task<LoanApplication?> GetByIdWithDetailsAsync(Guid id, CancellationToken cancellationToken = default);

    Task<(IEnumerable<LoanApplication> Items, int TotalCount)> GetByBorrowerIdAsync(
        Guid borrowerId, ApplicationStatus? status, int pageNumber, int pageSize,
        CancellationToken cancellationToken = default);

    Task<(IEnumerable<LoanApplication> Items, int TotalCount)> GetPendingForReviewAsync(
        ApplicationStatus? status, DateTime? dateFrom, DateTime? dateTo,
        decimal? minAmount, decimal? maxAmount,
        string? sortBy, bool ascending,
        int pageNumber, int pageSize,
        CancellationToken cancellationToken = default);

    Task<LoanApplication> AddAsync(LoanApplication application, CancellationToken cancellationToken = default);
    Task UpdateAsync(LoanApplication application, byte[] originalRowVersion, CancellationToken cancellationToken = default);

    /// <summary>Gets the next sequence value for ApplicationNumber generation.</summary>
    Task<int> GetNextApplicationNumberSequenceAsync(CancellationToken cancellationToken = default);
}
