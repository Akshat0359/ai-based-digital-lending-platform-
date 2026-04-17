using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Models;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Payments.Commands;
using VelocityCredit.Contracts.Payments;
using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;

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

    public InitiateRefundCommandHandler(
        IUnitOfWork unitOfWork,
        IRazorpayService razorpay,
        ICurrentUser currentUser,
        ILogger<InitiateRefundCommandHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
        _razorpay = razorpay;
    }

    public async Task<Result<PaymentDetailDto>> Handle(
        InitiateRefundCommand request,
        CancellationToken cancellationToken)
    {
        GetCurrentUserId("initiate refund");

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

        var refundedAt = DateTime.UtcNow;
        payment.Refund(result.RefundId, refundAmount, refundedAt);

        await _unitOfWork.PaymentStatusHistory.AddAsync(
            PaymentStatusHistory.Create(
                payment.Id, PaymentStatus.Captured, PaymentStatus.Refunded,
                CurrentUser.UserId ?? "System",
                $"Refund {result.RefundId}: {request.Reason}"),
            cancellationToken);

        await _unitOfWork.Payments.UpdateAsync(payment, payment.RowVersion, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        Logger.LogInformation(
            "Refunded payment {PaymentId} amount {Amount:0.00} (Razorpay refund {RefundId})",
            payment.Id, refundAmount, result.RefundId);

        var hydrated = await _unitOfWork.Payments.GetByIdWithHistoryAsync(payment.Id, cancellationToken);
        return Result<PaymentDetailDto>.Success(hydrated!.ToDetailDto());
    }
}
