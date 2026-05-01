using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Abstractions.Repositories.Payments;

/// <summary>Repository for payment data access.</summary>
public interface IPaymentRepository
{
    Task<Payment?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Loads the payment with its full status history.</summary>
    Task<Payment?> GetByIdWithHistoryAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Payment?> GetByRazorpayOrderIdAsync(string orderId, CancellationToken cancellationToken = default);
    Task<Payment?> GetByRazorpayPaymentIdAsync(string paymentId, CancellationToken cancellationToken = default);
    Task<Payment?> GetByReceiptAsync(string receipt, CancellationToken cancellationToken = default);

    Task<(IEnumerable<Payment> Items, int TotalCount)> GetByBorrowerIdAsync(
        Guid borrowerId, Guid? loanId, PaymentStatus? status, int pageNumber, int pageSize,
        CancellationToken cancellationToken = default);

    Task<(IEnumerable<Payment> Items, int TotalCount)> GetByLoanIdAsync(
        Guid loanId, int pageNumber, int pageSize,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Paginated payments for a loan filtered by <see cref="PaymentType"/> — used
    /// by the borrower auto-debit charges history (Phase 03 §22.3, B5). Items are
    /// returned newest-first by <c>CapturedAt</c> (falling back to
    /// <c>InitiatedAt</c> when not yet captured).
    /// </summary>
    Task<(IReadOnlyList<Payment> Items, int TotalCount)> GetByLoanIdAndTypeAsync(
        Guid loanId,
        PaymentType paymentType,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<Payment> AddAsync(Payment payment, CancellationToken cancellationToken = default);
    Task UpdateAsync(Payment payment, byte[] originalRowVersion, CancellationToken cancellationToken = default);

    /// <summary>Gets the next sequence value for PaymentNumber generation.</summary>
    Task<int> GetNextPaymentNumberSequenceAsync(CancellationToken cancellationToken = default);

    /// <summary>Returns payments still pending beyond the specified age threshold.</summary>
    Task<IEnumerable<Payment>> GetStalePaymentsAsync(TimeSpan olderThan, CancellationToken cancellationToken = default);

    /// <summary>Returns the count of payments matching the specified status with <c>InitiatedAt</c> before the cutoff time.</summary>
    Task<int> CountByStatusBeforeAsync(PaymentStatus status, DateTime initiatedBefore, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns all <see cref="PaymentStatus.Captured"/> and <see cref="PaymentStatus.Refunded"/>
    /// payments whose <see cref="Payment.CapturedAt"/> falls within [<paramref name="from"/>, <paramref name="to"/>]
    /// (inclusive). Used by reconciliation to compare DB payments against Razorpay settlements.
    /// </summary>
    Task<IReadOnlyList<Payment>> GetCapturedInRangeAsync(
        DateTime from, DateTime to, CancellationToken cancellationToken = default);
}
