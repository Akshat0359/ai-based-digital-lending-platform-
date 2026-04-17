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

    public async Task<CreditAssessment?> GetByIdForUpdateAsync(Guid id, CancellationToken cancellationToken = default) =>
        await DbSet.FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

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

    public async Task<(List<CreditAssessment> Items, int TotalCount)> GetAllPagedAsync(
        int page, int pageSize, CancellationToken cancellationToken = default)
    {
        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 10;
        if (pageSize > 100) pageSize = 100;

        var query = DbSet.AsNoTracking().OrderByDescending(a => a.AssessedAt);
        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        return (items, total);
    }

    public async Task<int> GetTotalCountAsync(CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking().CountAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<int> GetRecentByRiskLevelAsync(
        Domain.Enums.RiskLevel riskLevel, TimeSpan window, CancellationToken cancellationToken = default)
    {
        var cutoff = DateTimeOffset.UtcNow - window;
        return await DbSet.AsNoTracking()
            .CountAsync(a => a.RiskLevel == riskLevel && a.AssessedAt >= cutoff, cancellationToken);
    }
}
