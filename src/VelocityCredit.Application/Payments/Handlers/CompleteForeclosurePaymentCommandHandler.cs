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
/// Verifies the Razorpay signature on a foreclosure payment, captures the
/// payment, waives any remaining EMIs, and closes the loan.
/// </summary>
public class CompleteForeclosurePaymentCommandHandler
    : BaseCommandHandler, IRequestHandler<CompleteForeclosurePaymentCommand, Result<PaymentDetailDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IRazorpayService _razorpay;

    public CompleteForeclosurePaymentCommandHandler(
        IUnitOfWork unitOfWork,
        IRazorpayService razorpay,
        ICurrentUser currentUser,
        ILogger<CompleteForeclosurePaymentCommandHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
        _razorpay = razorpay;
    }

    public async Task<Result<PaymentDetailDto>> Handle(
        CompleteForeclosurePaymentCommand request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId("complete foreclosure");

        // Ownership first: a borrower can only complete foreclosure for their own loan.
        var borrower = await _unitOfWork.Borrowers.GetByUserIdAsync(userId, cancellationToken);
        if (borrower is null)
            return Result<PaymentDetailDto>.Failure("Borrower not found.");

        var loanOwnership = await _unitOfWork.Loans.GetByIdAsync(request.LoanId, cancellationToken);
        if (loanOwnership is null || loanOwnership.BorrowerId != borrower.Id)
            return Result<PaymentDetailDto>.Failure("Loan not found.");

        // Locate the in-flight foreclosure payment for this loan — the command doesn't
        // ship an order ID, so we look it up by the foreclosure receipt convention.
        var receipt = $"vc-foreclosure-{request.LoanId}";
        var payment = await _unitOfWork.Payments.GetByReceiptAsync(receipt, cancellationToken);
        if (payment is null || payment.RazorpayOrderId is null)
            return Result<PaymentDetailDto>.Failure(
                "No foreclosure order found for this loan — create one first.");

        if (payment.Status == PaymentStatus.Captured
            && payment.RazorpayPaymentId == request.RazorpayPaymentId)
        {
            var hydrated = await _unitOfWork.Payments.GetByIdWithHistoryAsync(payment.Id, cancellationToken);
            return Result<PaymentDetailDto>.Success(hydrated!.ToDetailDto());
        }

        if (!_razorpay.VerifyPaymentSignature(
                payment.RazorpayOrderId, request.RazorpayPaymentId, request.RazorpaySignature))
        {
            return Result<PaymentDetailDto>.Failure("Razorpay signature verification failed");
        }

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

        // Re-fetch the tracked payment entity (GetByReceiptAsync uses AsNoTracking).
        var tracked = await _unitOfWork.Payments.GetByIdAsync(payment.Id, cancellationToken)
                      ?? throw new InvalidOperationException("Payment disappeared");

        var capturedAt = detail?.CapturedAt ?? DateTime.UtcNow;
        var priorStatus = tracked.Status;
        tracked.MarkAsCaptured(
            request.RazorpayPaymentId,
            request.RazorpaySignature,
            detail?.Method,
            detail?.Vpa ?? detail?.Bank ?? detail?.CardNetwork,
            capturedAt);

        if (detail is not null)
        {
            tracked.GatewayFee = detail.Fee.HasValue ? detail.Fee.Value / 100m : null;
            tracked.GatewayTax = detail.Tax.HasValue ? detail.Tax.Value / 100m : null;
        }

        await _unitOfWork.PaymentStatusHistory.AddAsync(
            PaymentStatusHistory.Create(
                tracked.Id, priorStatus, PaymentStatus.Captured,
                CurrentUser.UserId ?? "System", "Foreclosure payment captured"),
            cancellationToken);

        // Close the loan: waive remaining unpaid EMIs, then transition Active → Closed.
        var loan = await _unitOfWork.Loans.GetByIdWithDetailsAsync(tracked.LoanId, cancellationToken);
        if (loan is null)
            return Result<PaymentDetailDto>.Failure("Loan not found for foreclosure payment");

        if (loan.Status == LoanStatus.Active)
        {
            foreach (var emi in loan.Emis)
            {
                if (emi.Status is not EmiStatus.Paid and not EmiStatus.Waived)
                    emi.Waive();
            }

            loan.CompleteForeclosure(tracked.Amount, DateOnly.FromDateTime(capturedAt));
        }

        await _unitOfWork.Payments.UpdateAsync(tracked, tracked.RowVersion, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        Logger.LogInformation("Closed loan {LoanId} via foreclosure payment {PaymentId}",
            loan.Id, tracked.Id);

        var final = await _unitOfWork.Payments.GetByIdWithHistoryAsync(tracked.Id, cancellationToken);
        return Result<PaymentDetailDto>.Success(final!.ToDetailDto());
    }
}
