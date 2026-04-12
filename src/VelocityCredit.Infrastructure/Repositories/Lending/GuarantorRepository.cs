using VelocityCredit.Application.Abstractions.Repositories.Lending;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace VelocityCredit.Infrastructure.Repositories.Lending;

public class GuarantorRepository : BaseRepository<Guarantor>, IGuarantorRepository
{
    public GuarantorRepository(ApplicationDbContext context) : base(context) { }

    public async Task<IEnumerable<Guarantor>> GetByApplicationIdAsync(Guid applicationId, CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking()
            .Where(g => g.LoanApplicationId == applicationId)
            .ToListAsync(cancellationToken);

    public async Task<Guarantor?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await DbSet.FirstOrDefaultAsync(g => g.Id == id, cancellationToken);

    public Task<Guarantor> AddAsync(Guarantor guarantor, CancellationToken cancellationToken = default)
    {
        DbSet.Add(guarantor);
        return Task.FromResult(guarantor);
    }

    public Task DeleteAsync(Guarantor guarantor, CancellationToken cancellationToken = default)
    {
        SoftDelete(guarantor);
        return Task.CompletedTask;
    }
}
