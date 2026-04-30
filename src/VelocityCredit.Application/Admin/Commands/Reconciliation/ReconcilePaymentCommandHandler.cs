using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Admin.Commands.Reconciliation;

/// <summary>
/// Handler for <see cref="ReconcilePaymentCommand"/>. Applies the
/// admin-supplied reconciliation status to the payment via the domain method
/// and persists through the unit of work. The command is wrapped in a
/// transaction by <c>TransactionBehaviour</c> (via <c>ITransactionalCommand</c>).
/// </summary>
public sealed class ReconcilePaymentCommandHandler
    : IRequestHandler<ReconcilePaymentCommand, Result<Guid>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<ReconcilePaymentCommandHandler> _logger;

    public ReconcilePaymentCommandHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<ReconcilePaymentCommandHandler> logger)
    {
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<Result<Guid>> Handle(
        ReconcilePaymentCommand request, CancellationToken cancellationToken)
    {
        if (request.PaymentId == Guid.Empty)
        {
            return Result<Guid>.Failure("PaymentId is required.");
        }

        if (request.Status == ReconciliationStatus.Pending)
        {
            return Result<Guid>.Failure(
                "Admin reconciliation must set a terminal status (Matched, Unmatched, or ManuallyVerified).");
        }

        var payment = await _unitOfWork.Payments.GetByIdAsync(request.PaymentId, cancellationToken);
        if (payment is null)
        {
            return Result<Guid>.Failure($"Payment {request.PaymentId} not found.");
        }

        if (payment.Status != PaymentStatus.Captured
            && payment.Status != PaymentStatus.Refunded
            && payment.Status != PaymentStatus.PartiallyRefunded)
        {
            return Result<Guid>.Failure(
                $"Cannot reconcile payment in status '{payment.Status}'. " +
                "Only Captured, PartiallyRefunded, or Refunded payments may be reconciled.");
        }

        Guid? adminId = null;
        if (!string.IsNullOrWhiteSpace(_currentUser.UserId)
            && Guid.TryParse(_currentUser.UserId, out var parsed))
        {
            adminId = parsed;
        }

        var originalRowVersion = payment.RowVersion;
        payment.SetReconciliation(request.Status, reportId: null, reconciledBy: adminId, notes: request.Notes);

        await _unitOfWork.Payments.UpdateAsync(payment, originalRowVersion, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Payment {PaymentId} manually reconciled to {Status} by admin {AdminId}",
            payment.Id, request.Status, adminId);

        return Result<Guid>.Success(payment.Id);
    }
}
