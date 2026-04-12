using VelocityCredit.Domain.Entities.Lending;

namespace VelocityCredit.Application.Abstractions.Repositories.Lending;

/// <summary>Repository for application status history (append-only audit log).</summary>
public interface IApplicationStatusHistoryRepository
{
    Task<IEnumerable<ApplicationStatusHistory>> GetByApplicationIdAsync(Guid applicationId, CancellationToken cancellationToken = default);
    Task AddAsync(ApplicationStatusHistory entry, CancellationToken cancellationToken = default);
}
