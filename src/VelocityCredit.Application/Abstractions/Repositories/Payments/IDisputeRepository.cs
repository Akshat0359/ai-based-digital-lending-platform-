using VelocityCredit.Domain.Entities.Payments;

namespace VelocityCredit.Application.Abstractions.Repositories.Payments;

/// <summary>Repository for the <see cref="Dispute"/> aggregate. Phase 02 §17.1.</summary>
public interface IDisputeRepository
{
    Task<Dispute?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Resolves a dispute by its Razorpay-issued id (idempotency key).</summary>
    Task<Dispute?> GetByRazorpayDisputeIdAsync(string razorpayDisputeId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Dispute>> GetByPaymentIdAsync(Guid paymentId, CancellationToken cancellationToken = default);

    Task<Dispute> AddAsync(Dispute dispute, CancellationToken cancellationToken = default);
    Task UpdateAsync(Dispute dispute, byte[] originalRowVersion, CancellationToken cancellationToken = default);
}
