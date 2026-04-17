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
/// Verifies the Razorpay signature returned by Checkout, captures the payment,
/// marks the EMI as paid, and updates the loan's outstanding balance.
/// Invoked by the <c>POST /payments/verify</c> endpoint right after the
/// client-side checkout succeeds.
/// </summary>
public class VerifyPaymentCommandHandler
    : BaseCommandHandler, IRequestHandler<VerifyPaymentCommand, Result<PaymentVerificationDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IRazorpayService _razorpay;

    public VerifyPaymentCommandHandler(
        IUnitOfWork unitOfWork,
        IRazorpayService razorpay,
        ICurrentUser currentUser,
        ILogger<VerifyPaymentCommandHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
        _razorpay = razorpay;
    }

    public async Task<Result<PaymentVerificationDto>> Handle(
        VerifyPaymentCommand request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId("verify payment");

        if (!_razorpay.VerifyPaymentSignature(
                request.RazorpayOrderId, request.RazorpayPaymentId, request.RazorpaySignature))
        {
            Logger.LogWarning(
                "Razorpay signature verification failed for order {OrderId}",
                request.RazorpayOrderId);
            return Result<PaymentVerificationDto>.Success(new PaymentVerificationDto
            {
                IsValid = false,
                PaymentId = Guid.Empty,
            });
        }

        var payment = await _unitOfWork.Payments.GetByRazorpayOrderIdAsync(
            request.RazorpayOrderId, cancellationToken);
        if (payment is null)
            return Result<PaymentVerificationDto>.Failure(
                $"No payment found for Razorpay order {request.RazorpayOrderId}");

        // Ownership: a borrower can only verify payments for their own loans.
        var borrower = await _unitOfWork.Borrowers.GetByUserIdAsync(userId, cancellationToken);
        if (borrower is null || payment.BorrowerId != borrower.Id)
            return Result<PaymentVerificationDto>.Failure(
                $"No payment found for Razorpay order {request.RazorpayOrderId}");

        // Idempotent on repeat posts (browser refresh after success).
        if (payment.Status == PaymentStatus.Captured
            && payment.RazorpayPaymentId == request.RazorpayPaymentId)
        {
            return Result<PaymentVerificationDto>.Success(new PaymentVerificationDto
            {
                IsValid = true,
                PaymentId = payment.Id,
            });
        }

        // Fetch richer payment details (method, fee, captured_at) from Razorpay.
        RazorpayPaymentDetail? detail = null;
        try
        {
            detail = await _razorpay.GetPaymentDetailAsync(request.RazorpayPaymentId, cancellationToken);
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex,
                "Could not fetch Razorpay payment detail for {PaymentId}; continuing with minimal data",
                request.RazorpayPaymentId);
        }

        var capturedAt = detail?.CapturedAt ?? DateTime.UtcNow;
        var method = detail?.Method;
        var methodDetail = detail?.Vpa ?? detail?.Bank ?? detail?.CardNetwork;

        // Capture the prior status BEFORE mutating, so the audit row is accurate
        // (it's almost always Processing, but preserve the real value).
        var priorStatus = payment.Status;

        payment.MarkAsCaptured(
            request.RazorpayPaymentId,
            request.RazorpaySignature,
            method,
            methodDetail,
            capturedAt);

        if (detail is not null)
        {
            payment.GatewayFee = detail.Fee.HasValue ? detail.Fee.Value / 100m : null;
            payment.GatewayTax = detail.Tax.HasValue ? detail.Tax.Value / 100m : null;
        }

        // Record the state transition.
        await _unitOfWork.PaymentStatusHistory.AddAsync(
            PaymentStatusHistory.Create(
                payment.Id, priorStatus, PaymentStatus.Captured,
                CurrentUser.UserId ?? "System", "Razorpay signature verified"),
            cancellationToken);

        // Apply the payment to the EMI + loan outstanding.
        if (payment.EmiId.HasValue)
        {
            var loan = await _unitOfWork.Loans.GetByIdWithDetailsAsync(payment.LoanId, cancellationToken);
            var emi = loan?.Emis.FirstOrDefault(e => e.Id == payment.EmiId.Value);
            if (loan is not null && emi is not null && emi.Status is not EmiStatus.Paid)
            {
                emi.RecordPayment(payment.Amount, payment.PaymentNumber, capturedAt);
                if (emi.Status == EmiStatus.Paid)
                {
                    loan.UpdateOutstandingAfterPayment(emi.PrincipalComponent, emi.InterestComponent);
                }
            }
        }

        await _unitOfWork.Payments.UpdateAsync(payment, payment.RowVersion, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        Logger.LogInformation(
            "Verified payment {PaymentNumber} (Razorpay {RazorpayPaymentId})",
            payment.PaymentNumber, payment.RazorpayPaymentId);

        return Result<PaymentVerificationDto>.Success(new PaymentVerificationDto
        {
            IsValid = true,
            PaymentId = payment.Id,
        });
    }
}
