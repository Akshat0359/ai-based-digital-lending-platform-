using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Abstractions.Repositories.Payments;

/// <summary>Repository for the <see cref="Dispute"/> aggregate. Phase 02 §17.1.</summary>
public interface IDisputeRepository
{
    Task<Dispute?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Resolves a dispute by its Razorpay-issued id (idempotency key).</summary>
    Task<Dispute?> GetByRazorpayDisputeIdAsync(string razorpayDisputeId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Dispute>> GetByPaymentIdAsync(Guid paymentId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns a paginated slice of disputes for the admin disputes list.
    /// Phase 03 §20.2 (A8).
    /// </summary>
    Task<(IReadOnlyList<Dispute> Items, int TotalCount)> ListAsync(
        DisputeStatus? status,
        DateTime? raisedFrom,
        DateTime? raisedTo,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<Dispute> AddAsync(Dispute dispute, CancellationToken cancellationToken = default);
    Task UpdateAsync(Dispute dispute, byte[] originalRowVersion, CancellationToken cancellationToken = default);
}
