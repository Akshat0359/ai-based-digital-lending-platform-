using VelocityCredit.Application.Abstractions.Repositories.AI;
using VelocityCredit.Domain.Entities.AI;
using VelocityCredit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace VelocityCredit.Infrastructure.Repositories.AI;

public class LoanRecommendationRepository : BaseRepository<LoanRecommendation>, ILoanRecommendationRepository
{
    public LoanRecommendationRepository(ApplicationDbContext context) : base(context) { }

    public async Task<LoanRecommendation?> GetLatestByBorrowerIdAsync(
        Guid borrowerId, CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking().Where(r => r.BorrowerId == borrowerId)
            .OrderByDescending(r => r.GeneratedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<LoanRecommendation> AddAsync(
        LoanRecommendation recommendation, CancellationToken cancellationToken = default)
    {
        DbSet.Add(recommendation);
        return Task.FromResult(recommendation);
    }

    public Task UpdateAsync(LoanRecommendation recommendation, CancellationToken cancellationToken = default)
    {
        DbSet.Update(recommendation);
        return Task.CompletedTask;
    }

    public async Task<int> GetTotalCountAsync(CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking().CountAsync(cancellationToken);
}
