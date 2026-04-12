using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Abstractions.Repositories.Lending;

/// <summary>Repository for loan product data access.</summary>
public interface ILoanProductRepository
{
    Task<LoanProduct?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<LoanProduct?> GetByCodeAsync(string code, CancellationToken cancellationToken = default);
    Task<IEnumerable<LoanProduct>> GetAllActiveAsync(CancellationToken cancellationToken = default);
    Task<(IEnumerable<LoanProduct> Items, int TotalCount)> GetPagedAsync(
        int pageNumber, int pageSize, LoanProductType? type = null, bool activeOnly = true,
        CancellationToken cancellationToken = default);
    Task<LoanProduct> AddAsync(LoanProduct product, CancellationToken cancellationToken = default);
    Task UpdateAsync(LoanProduct product, byte[] originalRowVersion, CancellationToken cancellationToken = default);
}
