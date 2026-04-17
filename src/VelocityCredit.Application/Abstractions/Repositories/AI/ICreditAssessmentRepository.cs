using VelocityCredit.Domain.Entities.AI;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Abstractions.Repositories.AI;

/// <summary>Repository for credit assessment data access.</summary>
public interface ICreditAssessmentRepository
{
    Task<CreditAssessment?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Returns a tracked entity suitable for mutation and subsequent save.</summary>
    Task<CreditAssessment?> GetByIdForUpdateAsync(Guid id, CancellationToken cancellationToken = default);

    Task<CreditAssessment?> GetLatestByBorrowerIdAsync(
        Guid borrowerId, CancellationToken cancellationToken = default);

    Task<CreditAssessment?> GetByLoanApplicationIdAsync(
        Guid loanApplicationId, CancellationToken cancellationToken = default);

    Task<CreditAssessment> AddAsync(
        CreditAssessment assessment, CancellationToken cancellationToken = default);

    Task UpdateAsync(CreditAssessment assessment, CancellationToken cancellationToken = default);

    /// <summary>Returns a page of assessments ordered by AssessedAt descending and total count.</summary>
    Task<(List<CreditAssessment> Items, int TotalCount)> GetAllPagedAsync(
        int page, int pageSize, CancellationToken cancellationToken = default);

    /// <summary>Returns the total count of credit assessments across all borrowers.</summary>
    Task<int> GetTotalCountAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the count of credit assessments with the specified risk level
    /// that were assessed within the given time window.
    /// Used by AdminAlertJob to detect recent high-risk applications.
    /// </summary>
    Task<int> GetRecentByRiskLevelAsync(
        RiskLevel riskLevel, TimeSpan window, CancellationToken cancellationToken = default);
}
