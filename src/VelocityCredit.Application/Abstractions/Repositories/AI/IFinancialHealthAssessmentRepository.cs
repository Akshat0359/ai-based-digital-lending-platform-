using VelocityCredit.Domain.Entities.AI;

namespace VelocityCredit.Application.Abstractions.Repositories.AI;

/// <summary>Repository for financial health assessment data access.</summary>
public interface IFinancialHealthAssessmentRepository
{
    Task<FinancialHealthAssessment?> GetLatestByBorrowerIdAsync(
        Guid borrowerId, CancellationToken cancellationToken = default);

    Task<FinancialHealthAssessment?> GetByFinancialStatementIdAsync(
        Guid financialStatementId, CancellationToken cancellationToken = default);

    Task<FinancialHealthAssessment> AddAsync(
        FinancialHealthAssessment assessment, CancellationToken cancellationToken = default);

    Task UpdateAsync(
        FinancialHealthAssessment assessment, CancellationToken cancellationToken = default);

    /// <summary>Returns the total count of financial health assessments across all borrowers.</summary>
    Task<int> GetTotalCountAsync(CancellationToken cancellationToken = default);
}
