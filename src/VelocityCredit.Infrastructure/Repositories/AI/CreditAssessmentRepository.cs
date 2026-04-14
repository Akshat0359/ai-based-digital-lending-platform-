using VelocityCredit.Application.Abstractions.Repositories.AI;
using VelocityCredit.Domain.Entities.AI;
using VelocityCredit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace VelocityCredit.Infrastructure.Repositories.AI;

public class CreditAssessmentRepository : BaseRepository<CreditAssessment>, ICreditAssessmentRepository
{
    public CreditAssessmentRepository(ApplicationDbContext context) : base(context) { }

    public async Task<CreditAssessment?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

    public async Task<CreditAssessment?> GetLatestByBorrowerIdAsync(
        Guid borrowerId, CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking().Where(a => a.BorrowerId == borrowerId)
            .OrderByDescending(a => a.AssessedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<CreditAssessment?> GetByLoanApplicationIdAsync(
        Guid loanApplicationId, CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking().Where(a => a.LoanApplicationId == loanApplicationId)
            .OrderByDescending(a => a.AssessedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<CreditAssessment> AddAsync(
        CreditAssessment assessment, CancellationToken cancellationToken = default)
    {
        DbSet.Add(assessment);
        return Task.FromResult(assessment);
    }

    public Task UpdateAsync(CreditAssessment assessment, CancellationToken cancellationToken = default)
    {
        DbSet.Update(assessment);
        return Task.CompletedTask;
    }
}
