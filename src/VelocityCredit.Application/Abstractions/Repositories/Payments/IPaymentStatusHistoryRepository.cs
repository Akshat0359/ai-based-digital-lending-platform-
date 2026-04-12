using VelocityCredit.Domain.Entities.Payments;

namespace VelocityCredit.Application.Abstractions.Repositories.Payments;

/// <summary>Repository for payment status history entries.</summary>
public interface IPaymentStatusHistoryRepository
{
    Task<IEnumerable<PaymentStatusHistory>> GetByPaymentIdAsync(Guid paymentId, CancellationToken cancellationToken = default);
    Task<PaymentStatusHistory> AddAsync(PaymentStatusHistory entry, CancellationToken cancellationToken = default);
}
