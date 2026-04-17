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
/// Creates a Razorpay order for an EMI payment and persists a <see cref="Payment"/>
/// row in <see cref="PaymentStatus.Processing"/> so the caller can hand the
/// returned order ID to the Razorpay Checkout JS.
/// </summary>
/// <remarks>
/// Idempotency is enforced via <see cref="CreatePaymentOrderCommand.IdempotencyKey"/>
/// and <see cref="Payment.Receipt"/>. Double-clicks on the "Pay EMI" button return the
/// existing order rather than creating a duplicate at the gateway.
/// </remarks>
public class CreatePaymentOrderCommandHandler
    : BaseCommandHandler, IRequestHandler<CreatePaymentOrderCommand, Result<PaymentOrderDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IRazorpayService _razorpay;

    public CreatePaymentOrderCommandHandler(
        IUnitOfWork unitOfWork,
        IRazorpayService razorpay,
        ICurrentUser currentUser,
        ILogger<CreatePaymentOrderCommandHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
        _razorpay = razorpay;
    }

    public async Task<Result<PaymentOrderDto>> Handle(
        CreatePaymentOrderCommand request,
        CancellationToken cancellationToken)
    {
        GetCurrentUserId("create payment order");

        var loan = await _unitOfWork.Loans.GetByIdWithDetailsAsync(request.LoanId, cancellationToken);
        if (loan is null)
            return Result<PaymentOrderDto>.Failure("Loan not found");

        if (loan.Status != LoanStatus.Active)
            return Result<PaymentOrderDto>.Failure(
                $"EMIs can only be paid for Active loans (current status: {loan.Status}).");

        var emi = loan.Emis.FirstOrDefault(e => e.Id == request.EmiId);
        if (emi is null)
            return Result<PaymentOrderDto>.Failure("EMI not found for this loan");

        if (emi.Status is EmiStatus.Paid or EmiStatus.Waived)
            return Result<PaymentOrderDto>.Failure(
                $"EMI #{emi.InstallmentNumber} is already {emi.Status}.");

        if (request.Amount <= 0 || request.Amount > emi.TotalAmount + emi.LateFee + 1m)
            return Result<PaymentOrderDto>.Failure(
                $"Payment amount {request.Amount:0.00} does not match EMI dues ({emi.TotalAmount + emi.LateFee:0.00}).");

        // Idempotency — return the existing non-failed order rather than opening a new one.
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
                KeyId = string.Empty,
            });
        }

        var notes = new Dictionary<string, string>
        {
            ["loan_id"] = loan.Id.ToString(),
            ["loan_number"] = loan.LoanNumber,
            ["emi_id"] = emi.Id.ToString(),
            ["installment_number"] = emi.InstallmentNumber.ToString(),
        };

        RazorpayOrderResult order;
        try
        {
            order = await _razorpay.CreateOrderAsync(
                request.Amount, receipt, "INR", notes, cancellationToken);
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Razorpay order creation failed for EMI {EmiId}", emi.Id);
            return Result<PaymentOrderDto>.Failure($"Razorpay order creation failed: {ex.Message}");
        }

        var sequence = await _unitOfWork.Payments.GetNextPaymentNumberSequenceAsync(cancellationToken);
        var payment = new Payment
        {
            LoanId = loan.Id,
            EmiId = emi.Id,
            BorrowerId = loan.BorrowerId,
            PaymentNumber = $"VCP-{DateTime.UtcNow:yyyyMMdd}-{sequence:D5}",
            Amount = request.Amount,
            Currency = "INR",
            PaymentType = PaymentType.EmiPayment,
            Status = PaymentStatus.Initiated,
            Receipt = receipt,
            RazorpayOrderId = order.OrderId,
            InitiatedAt = DateTime.UtcNow,
        };
        payment.MarkAsProcessing(order.OrderId);

        await _unitOfWork.Payments.AddAsync(payment, cancellationToken);
        await _unitOfWork.PaymentStatusHistory.AddAsync(
            PaymentStatusHistory.Create(
                payment.Id, PaymentStatus.Initiated, PaymentStatus.Processing,
                CurrentUser.UserId ?? "System", "Razorpay order created"),
            cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        Logger.LogInformation(
            "Created Razorpay order {OrderId} for EMI {EmiId} (payment {PaymentId})",
            order.OrderId, emi.Id, payment.Id);

        return Result<PaymentOrderDto>.Success(new PaymentOrderDto
        {
            PaymentId = payment.Id,
            RazorpayOrderId = order.OrderId,
            Amount = request.Amount,
            Currency = order.Currency,
            Receipt = receipt,
            KeyId = string.Empty,
        });
    }
}
