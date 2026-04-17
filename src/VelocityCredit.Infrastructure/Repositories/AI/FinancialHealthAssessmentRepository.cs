using VelocityCredit.Application.Abstractions.Repositories.AI;
using VelocityCredit.Domain.Entities.AI;
using VelocityCredit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace VelocityCredit.Infrastructure.Repositories.AI;

public class FinancialHealthAssessmentRepository
    : BaseRepository<FinancialHealthAssessment>, IFinancialHealthAssessmentRepository
{
    public FinancialHealthAssessmentRepository(ApplicationDbContext context) : base(context) { }

    public async Task<FinancialHealthAssessment?> GetLatestByBorrowerIdAsync(
        Guid borrowerId, CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking().Where(a => a.BorrowerId == borrowerId)
            .OrderByDescending(a => a.AssessedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<FinancialHealthAssessment?> GetByFinancialStatementIdAsync(
        Guid financialStatementId, CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking().FirstOrDefaultAsync(
            a => a.FinancialStatementId == financialStatementId, cancellationToken);

    public Task<FinancialHealthAssessment> AddAsync(
        FinancialHealthAssessment assessment, CancellationToken cancellationToken = default)
    {
        DbSet.Add(assessment);
        return Task.FromResult(assessment);
    }

    public Task UpdateAsync(
        FinancialHealthAssessment assessment, CancellationToken cancellationToken = default)
    {
        DbSet.Update(assessment);
        return Task.CompletedTask;
    }

    public async Task<int> GetTotalCountAsync(CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking().CountAsync(cancellationToken);
}
