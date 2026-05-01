using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Payments.Services;

/// <summary>
/// Shared finaliser for a refund that has just transitioned to
/// <see cref="RefundStatus.Processed"/>. Both the
/// <c>refund.processed</c> webhook handler and <c>RefundReconcileJob</c>
/// (Phase 02 §13.3) call this so the parent <see cref="Payment"/> aggregate,
/// the related <c>Emi</c>, and the parent <c>Loan</c> are reversed
/// consistently — closing the gap where a missed webhook would otherwise
/// leave the payment <see cref="PaymentStatus.Captured"/> while the refund
/// row was settled.
/// </summary>
public interface IRefundFinalizer
{
    /// <summary>
    /// Applies the post-processing reconciliation for a refund whose status is
    /// already <see cref="RefundStatus.Processed"/>. Updates the parent
    /// payment's status, and on a full refund of an EMI / AutoDebit payment
    /// reverts the EMI back to <see cref="EmiStatus.Due"/> and credits the
    /// loan's outstanding balances.
    /// </summary>
    /// <returns><c>true</c> when the refund was applied to the parent payment;
    /// <c>false</c> when the parent payment could not be located (the caller
    /// will typically log a warning and skip).</returns>
    Task<bool> ApplyAsync(Refund refund, CancellationToken cancellationToken = default);
}

/// <inheritdoc />
public sealed class RefundFinalizer : IRefundFinalizer
{
    private readonly IUnitOfWork _uow;
    private readonly ILogger<RefundFinalizer> _logger;

    public RefundFinalizer(IUnitOfWork uow, ILogger<RefundFinalizer> logger)
    {
        _uow = uow;
        _logger = logger;
    }

    public async Task<bool> ApplyAsync(Refund refund, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(refund);
        if (refund.Status != RefundStatus.Processed)
            throw new InvalidOperationException(
                $"RefundFinalizer.ApplyAsync requires a Processed refund, but {refund.Id} is {refund.Status}.");

        var payment = await _uow.Payments.GetByIdAsync(refund.PaymentId, cancellationToken);
        if (payment is null)
        {
            _logger.LogWarning(
                "Refund {RefundId} processed but parent payment {PaymentId} not found",
                refund.Id, refund.PaymentId);
            return false;
        }

        payment.RegisterRefund(refund);

        // §13.4 — on full refund of an EMI / AutoDebit payment, reverse the
        // EMI back to Due so the next billing cycle re-collects.
        if (payment.Status == PaymentStatus.Refunded
            && payment.EmiId.HasValue
            && payment.PaymentType is PaymentType.EmiPayment or PaymentType.AutoDebit)
        {
            var loan = await _uow.Loans.GetByIdWithDetailsAsync(payment.LoanId, cancellationToken);
            var emi = loan?.Emis.FirstOrDefault(e => e.Id == payment.EmiId.Value);

            if (emi is not null && emi.Status == EmiStatus.Paid)
            {
                if (loan is not null && loan.Status == LoanStatus.Closed)
                {
                    // Refund.Refunds against a Closed loan would leave the loan
                    // in an inconsistent state (Closed but OutstandingPrincipal > 0).
                    // We do NOT mutate the loan / EMI here; instead we surface
                    // the case for explicit admin reconciliation. The refund row
                    // itself remains the source of truth; ops will reopen the
                    // loan via a dedicated admin tool if needed.
                    _logger.LogError(
                        "Refund {RefundId} reverses EMI {EmiId} on Closed loan {LoanId} — " +
                        "loan was not mutated. Manual reconciliation required.",
                        refund.Id, emi.Id, loan.Id);
                }
                else
                {
                    emi.Status = EmiStatus.Due;
                    emi.PaidAmount = 0m;
                    emi.PaidAt = null;
                    emi.PaymentReferenceId = null;
                    if (loan is not null)
                    {
                        loan.OutstandingPrincipal += emi.PrincipalComponent;
                        loan.OutstandingAmount += emi.TotalAmount;
                        loan.PaidEmiCount = Math.Max(0, loan.PaidEmiCount - 1);
                    }
                }
            }
        }

        await _uow.Payments.UpdateAsync(payment, payment.RowVersion, cancellationToken);
        return true;
    }
}
