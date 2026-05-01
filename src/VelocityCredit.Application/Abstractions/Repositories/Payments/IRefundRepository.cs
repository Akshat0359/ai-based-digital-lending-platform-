using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Abstractions.Repositories.Payments;

/// <summary>
/// Repository for the first-class <see cref="Refund"/> aggregate. Phase 02 §17.1.
/// </summary>
public interface IRefundRepository
{
    Task<Refund?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Resolves a refund by its Razorpay-issued id (idempotency key for webhooks).</summary>
    Task<Refund?> GetByRazorpayRefundIdAsync(string razorpayRefundId, CancellationToken cancellationToken = default);

    /// <summary>All refunds (any status) recorded against the supplied payment.</summary>
    Task<IReadOnlyList<Refund>> GetByPaymentIdAsync(Guid paymentId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Used by the WS-5 RefundReconcileJob to find refunds that are still
    /// <see cref="RefundStatus.Pending"/> beyond the supplied threshold.
    /// </summary>
    Task<IReadOnlyList<Refund>> GetPendingOlderThanAsync(DateTime threshold, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns a paginated slice of refunds for the admin refunds list.
    /// Phase 03 §20.2 (A6).
    /// </summary>
    Task<(IReadOnlyList<Refund> Items, int TotalCount)> ListAsync(
        RefundStatus? status,
        DateTime? initiatedFrom,
        DateTime? initiatedTo,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<Refund> AddAsync(Refund refund, CancellationToken cancellationToken = default);
    Task UpdateAsync(Refund refund, byte[] originalRowVersion, CancellationToken cancellationToken = default);
}
