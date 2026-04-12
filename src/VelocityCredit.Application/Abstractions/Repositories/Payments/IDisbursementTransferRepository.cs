using VelocityCredit.Domain.Entities.Payments;

namespace VelocityCredit.Application.Abstractions.Repositories.Payments;

/// <summary>Repository for loan disbursement transfer data access.</summary>
public interface IDisbursementTransferRepository
{
    Task<DisbursementTransfer?> GetByLoanIdAsync(Guid loanId, CancellationToken cancellationToken = default);
    Task<DisbursementTransfer?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IEnumerable<DisbursementTransfer>> GetPendingTransfersAsync(CancellationToken cancellationToken = default);
    Task<DisbursementTransfer> AddAsync(DisbursementTransfer transfer, CancellationToken cancellationToken = default);
    Task UpdateAsync(DisbursementTransfer transfer, byte[] originalRowVersion, CancellationToken cancellationToken = default);
}
