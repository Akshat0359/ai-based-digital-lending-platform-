using VelocityCredit.Domain.Entities.Lending;

namespace VelocityCredit.Application.Abstractions.Repositories.Lending;

/// <summary>Repository for guarantor data access.</summary>
public interface IGuarantorRepository
{
    Task<IEnumerable<Guarantor>> GetByApplicationIdAsync(Guid applicationId, CancellationToken cancellationToken = default);
    Task<Guarantor?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Guarantor> AddAsync(Guarantor guarantor, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guarantor guarantor, CancellationToken cancellationToken = default);
}
