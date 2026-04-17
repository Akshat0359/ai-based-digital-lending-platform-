using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Models;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Payments.Commands;
using VelocityCredit.Contracts.Payments;
using VelocityCredit.Domain.Common;
using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Payments.Handlers;

/// <summary>
/// Computes the foreclosure amount (outstanding principal + accrued interest +
/// prepayment penalty) and opens a Razorpay order so the borrower can pay off
/// the loan in a single transaction. Mirrors
/// <see cref="CreatePaymentOrderCommandHandler"/> in its handling of the
/// unique <c>Receipt</c> index: a Failed payment row is reset via
/// <see cref="Payment.PrepareRetry"/> rather than duplicated.
/// </summary>
public class CreateForeclosureOrderCommandHandler
    : BaseCommandHandler, IRequestHandler<CreateForeclosureOrderCommand, Result<PaymentOrderDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IRazorpayService _razorpay;

    public CreateForeclosureOrderCommandHandler(
        IUnitOfWork unitOfWork,
        IRazorpayService razorpay,
        ICurrentUser currentUser,
        ILogger<CreateForeclosureOrderCommandHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
        _razorpay = razorpay;
    }

    public async Task<Result<PaymentOrderDto>> Handle(
        CreateForeclosureOrderCommand request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId("create foreclosure order");

        var loan = await _unitOfWork.Loans.GetByIdAsync(request.LoanId, cancellationToken);
        if (loan is null)
            return Result<PaymentOrderDto>.Failure("Loan not found");

        var borrower = await _unitOfWork.Borrowers.GetByUserIdAsync(userId, cancellationToken);
        if (borrower is null || loan.BorrowerId != borrower.Id)
            return Result<PaymentOrderDto>.Failure("Loan not found");

        if (loan.Status != LoanStatus.Active)
            return Result<PaymentOrderDto>.Failure(
                $"Only Active loans can be foreclosed (current status: {loan.Status}).");

        var product = await _unitOfWork.LoanProducts.GetByIdAsync(loan.LoanProductId, cancellationToken);
        decimal penaltyPercent = product?.PrepaymentPenaltyPercent ?? 0m;

        decimal monthlyRate = loan.InterestRatePerAnnum / 12m / 100m;
        decimal accruedInterest = MoneyConstants.Round(loan.OutstandingPrincipal * monthlyRate);
        decimal penalty = MoneyConstants.Round(loan.OutstandingPrincipal * penaltyPercent / 100m);
        decimal total = MoneyConstants.Round(loan.OutstandingPrincipal + accruedInterest + penalty);

        if (Math.Abs(request.Amount - total) > 1m)
            return Result<PaymentOrderDto>.Failure(
                $"Foreclosure amount mismatch — expected {total:0.00}, got {request.Amount:0.00}.");

        var receipt = request.IdempotencyKey;
        var existing = await _unitOfWork.Payments.GetByReceiptAsync(receipt, cancellationToken);

        if (existing is not null && existing.Status != PaymentStatus.Failed)
        {
            return Result<PaymentOrderDto>.Success(new PaymentOrderDto
            {
                PaymentId = existing.Id,
                RazorpayOrderId = existing.RazorpayOrderId ?? string.Empty,
                Amount = existing.Amount,
                Currency = existing.Currency,
                Receipt = existing.Receipt,
                KeyId = _razorpay.KeyId,
            });
        }

        var notes = new Dictionary<string, string>
        {
            ["loan_id"] = loan.Id.ToString(),
            ["loan_number"] = loan.LoanNumber,
            ["purpose"] = "foreclosure",
            ["penalty"] = penalty.ToString("0.00"),
        };

        RazorpayOrderResult order;
        try
        {
            order = await _razorpay.CreateOrderAsync(total, receipt, "INR", notes, cancellationToken);
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Razorpay order creation failed for foreclosure of loan {LoanId}", loan.Id);
            return Result<PaymentOrderDto>.Failure($"Razorpay order creation failed: {ex.Message}");
        }

        Payment payment;
        if (existing is not null)
        {
            var tracked = await _unitOfWork.Payments.GetByIdAsync(existing.Id, cancellationToken);
            if (tracked is null)
                return Result<PaymentOrderDto>.Failure("Payment row disappeared between lookup and retry.");

            tracked.Amount = total;
            tracked.PrepareRetry();
            tracked.MarkAsProcessing(order.OrderId);
            await _unitOfWork.Payments.UpdateAsync(tracked, tracked.RowVersion, cancellationToken);
            payment = tracked;

            await _unitOfWork.PaymentStatusHistory.AddAsync(
                PaymentStatusHistory.Create(
                    payment.Id, PaymentStatus.Failed, PaymentStatus.Processing,
                    CurrentUser.UserId ?? "System", "Foreclosure order re-created after previous failure"),
                cancellationToken);
        }
        else
        {
            var sequence = await _unitOfWork.Payments.GetNextPaymentNumberSequenceAsync(cancellationToken);
            payment = new Payment
            {
                LoanId = loan.Id,
                EmiId = null,
                BorrowerId = loan.BorrowerId,
                PaymentNumber = $"VCP-{DateTime.UtcNow:yyyyMMdd}-{sequence:D5}",
                Amount = total,
                Currency = "INR",
                PaymentType = PaymentType.Foreclosure,
                Status = PaymentStatus.Initiated,
                Receipt = receipt,
                InitiatedAt = DateTime.UtcNow,
            };
            payment.MarkAsProcessing(order.OrderId);

            await _unitOfWork.Payments.AddAsync(payment, cancellationToken);
            await _unitOfWork.PaymentStatusHistory.AddAsync(
                PaymentStatusHistory.Create(
                    payment.Id, PaymentStatus.Initiated, PaymentStatus.Processing,
                    CurrentUser.UserId ?? "System", "Foreclosure order created"),
                cancellationToken);
        }

        loan.ForeclosureAmount = total;
        loan.ForeclosurePenalty = penalty;
        await _unitOfWork.Loans.UpdateAsync(loan, loan.RowVersion, cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        Logger.LogInformation(
            "Created foreclosure order {OrderId} for loan {LoanId} (total {Total:0.00}, penalty {Penalty:0.00})",
            order.OrderId, loan.Id, total, penalty);

        return Result<PaymentOrderDto>.Success(new PaymentOrderDto
        {
            PaymentId = payment.Id,
            RazorpayOrderId = order.OrderId,
            Amount = total,
            Currency = order.Currency,
            Receipt = receipt,
            KeyId = _razorpay.KeyId,
        });
    }
}
