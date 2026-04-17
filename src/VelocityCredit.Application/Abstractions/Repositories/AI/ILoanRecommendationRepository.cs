using VelocityCredit.Domain.Entities.AI;

namespace VelocityCredit.Application.Abstractions.Repositories.AI;

/// <summary>Repository for loan recommendation data access.</summary>
public interface ILoanRecommendationRepository
{
    Task<LoanRecommendation?> GetLatestByBorrowerIdAsync(
        Guid borrowerId, CancellationToken cancellationToken = default);

    Task<LoanRecommendation> AddAsync(
        LoanRecommendation recommendation, CancellationToken cancellationToken = default);

    Task UpdateAsync(LoanRecommendation recommendation, CancellationToken cancellationToken = default);

    /// <summary>Returns the total count of recommendations across all borrowers.</summary>
    Task<int> GetTotalCountAsync(CancellationToken cancellationToken = default);
}
