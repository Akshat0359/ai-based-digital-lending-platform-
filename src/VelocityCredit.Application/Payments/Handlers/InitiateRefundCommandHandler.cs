using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Models;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Payments.Commands;
using VelocityCredit.Contracts.Payments;
using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;
using Refund = VelocityCredit.Domain.Entities.Payments.Refund;

namespace VelocityCredit.Application.Payments.Handlers;

/// <summary>
/// Admin-invoked handler that issues a full or partial refund against a
/// captured Razorpay payment. Writes the refund metadata back onto the
/// <see cref="Payment"/> via <see cref="Payment.Refund"/> and appends a
/// status-history row.
/// </summary>
public class InitiateRefundCommandHandler
    : BaseCommandHandler, IRequestHandler<InitiateRefundCommand, Result<PaymentDetailDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IRazorpayService _razorpay;
    private readonly IRazorpayOptionsView _options;

    public InitiateRefundCommandHandler(
        IUnitOfWork unitOfWork,
        IRazorpayService razorpay,
        IRazorpayOptionsView options,
        ICurrentUser currentUser,
        ILogger<InitiateRefundCommandHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
        _razorpay = razorpay;
        _options = options;
    }

    public async Task<Result<PaymentDetailDto>> Handle(
        InitiateRefundCommand request,
        CancellationToken cancellationToken)
    {
        var initiatorId = GetCurrentUserId("initiate refund");

        var payment = await _unitOfWork.Payments.GetByIdAsync(request.PaymentId, cancellationToken);
        if (payment is null)
            return Result<PaymentDetailDto>.Failure("Payment not found");

        if (payment.Status != PaymentStatus.Captured)
            return Result<PaymentDetailDto>.Failure(
                $"Only Captured payments can be refunded (current status: {payment.Status}).");

        if (string.IsNullOrEmpty(payment.RazorpayPaymentId))
            return Result<PaymentDetailDto>.Failure(
                "Payment is missing RazorpayPaymentId — cannot issue refund.");

        var refundAmount = request.Amount ?? payment.Amount;
        if (refundAmount <= 0 || refundAmount > payment.Amount)
            return Result<PaymentDetailDto>.Failure(
                $"Refund amount must be between 0 and {payment.Amount:0.00}.");

        // Phase 04 §27.4 — 4-eyes / dual-approval gate. Refunds at or above the
        // configured threshold (default ₹50,000) require a second admin's
        // approval, surfaced in the request as SecondaryApproverId. The
        // approver must be a different user from the initiator. The threshold
        // value itself is configurable via Razorpay:RefundDualApprovalThresholdRupees.
        var threshold = _options.Snapshot.RefundDualApprovalThresholdRupees;
        if (refundAmount >= threshold && threshold > 0m)
        {
            if (request.SecondaryApproverId is null || request.SecondaryApproverId == Guid.Empty)
                return Result<PaymentDetailDto>.Failure(
                    $"Refunds of ₹{refundAmount:0.00} require a second approver (SecondaryApproverId). " +
                    $"Threshold: ₹{threshold:0.00}.");

            if (request.SecondaryApproverId == initiatorId)
                return Result<PaymentDetailDto>.Failure(
                    "SecondaryApproverId must be a different admin from the initiator (4-eyes rule).");

            Logger.LogInformation(
                "Dual-approval refund: payment {PaymentId} amount {Amount:0.00}, initiator {Initiator}, approver {Approver}",
                payment.Id, refundAmount, initiatorId, request.SecondaryApproverId);
        }

        // Phase 02 §13 — first-class Refund aggregate. Reserves capacity against
        // the un-refunded balance (counting Initiated/Pending/Processed siblings)
        // so two concurrent admin refunds cannot over-refund.
        var initiatedAt = DateTime.UtcNow;
        Refund refundEntity;
        try
        {
            refundEntity = payment.CreateRefund(
                refundAmount, request.Reason,
                initiatorId,
                initiatedAt);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentOutOfRangeException)
        {
            return Result<PaymentDetailDto>.Failure(ex.Message);
        }

        RazorpayRefundResult result;
        try
        {
            result = await _razorpay.CreateRefundAsync(
                payment.RazorpayPaymentId,
                amountInRupees: request.Amount, // null → full refund at Razorpay
                reason: request.Reason,
                cancellationToken);
        }
        catch (Exception ex)
        {
            Logger.LogError(ex,
                "Razorpay refund failed for payment {PaymentId}", payment.Id);
            return Result<PaymentDetailDto>.Failure($"Razorpay refund failed: {ex.Message}");
        }

        // Move from Initiated → Pending; refund.processed webhook will finalise
        // the state machine via RegisterRefund.
        refundEntity.MarkPending(result.RefundId);

        await _unitOfWork.Refunds.AddAsync(refundEntity, cancellationToken);

        // The Refund aggregate itself is the audit trail for this event; we
        // intentionally do NOT write a no-op (FromStatus == ToStatus)
        // PaymentStatusHistory row here. PaymentStatusHistory is the audit
        // trail for actual Payment status transitions only — a refund being
        // initiated against a Captured payment is not a Payment transition.
        await _unitOfWork.Payments.UpdateAsync(payment, payment.RowVersion, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        Logger.LogInformation(
            "Initiated refund for payment {PaymentId} amount {Amount:0.00} (Razorpay refund {RefundId})",
            payment.Id, refundAmount, result.RefundId);

        var hydrated = await _unitOfWork.Payments.GetByIdWithHistoryAsync(payment.Id, cancellationToken);
        return Result<PaymentDetailDto>.Success(hydrated!.ToDetailDto());
    }
}
