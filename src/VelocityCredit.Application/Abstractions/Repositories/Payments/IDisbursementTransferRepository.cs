using VelocityCredit.Domain.Entities.Payments;

namespace VelocityCredit.Application.Abstractions.Repositories.Payments;

/// <summary>Repository for loan disbursement transfer data access.</summary>
public interface IDisbursementTransferRepository
{
    Task<DisbursementTransfer?> GetByLoanIdAsync(Guid loanId, CancellationToken cancellationToken = default);
    Task<DisbursementTransfer?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the transfer whose <c>RazorpayTransferId</c> matches the supplied id.
    /// Used by the WS-4 transfer webhook handlers (transfer.processed/failed/reversed).
    /// </summary>
    Task<DisbursementTransfer?> GetByRazorpayTransferIdAsync(string razorpayTransferId, CancellationToken cancellationToken = default);

    Task<IEnumerable<DisbursementTransfer>> GetPendingTransfersAsync(CancellationToken cancellationToken = default);
    Task<DisbursementTransfer> AddAsync(DisbursementTransfer transfer, CancellationToken cancellationToken = default);
    Task UpdateAsync(DisbursementTransfer transfer, byte[] originalRowVersion, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the count of disbursement transfers with Failed status
    /// created since the specified time. Used by AdminAlertJob to detect recent failures.
    /// </summary>
    Task<int> GetFailedCountSinceAsync(DateTimeOffset since, CancellationToken cancellationToken = default);
}
