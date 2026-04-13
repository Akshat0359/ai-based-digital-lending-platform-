using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Payments.Queries;
using VelocityCredit.Contracts.Payments;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Payments.Handlers;

/// <summary>Returns a payment receipt suitable for PDF generation.</summary>
public class GetPaymentReceiptQueryHandler
    : BaseCommandHandler, IRequestHandler<GetPaymentReceiptQuery, Result<PaymentReceiptDto>>
{
    private readonly IUnitOfWork _unitOfWork;

    public GetPaymentReceiptQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<GetPaymentReceiptQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<PaymentReceiptDto>> Handle(
        GetPaymentReceiptQuery request,
        CancellationToken cancellationToken)
    {
        GetCurrentUserId("get payment receipt");

        var payment = await _unitOfWork.Payments.GetByIdAsync(request.PaymentId, cancellationToken);
        if (payment is null)
            return Result<PaymentReceiptDto>.Failure("Payment not found");

        if (payment.Status != PaymentStatus.Captured)
            return Result<PaymentReceiptDto>.Failure("Receipt is only available for captured payments");

        var loan = await _unitOfWork.Loans.GetByIdAsync(payment.LoanId, cancellationToken);
        if (loan is null)
            return Result<PaymentReceiptDto>.Failure("Associated loan not found");

        Domain.Entities.Lending.Emi? emi = null;
        if (payment.EmiId.HasValue)
        {
            var emis = await _unitOfWork.Emis.GetByLoanIdAsync(payment.LoanId, cancellationToken);
            emi = emis.FirstOrDefault(e => e.Id == payment.EmiId.Value);
        }

        return Result<PaymentReceiptDto>.Success(payment.ToReceiptDto(loan, emi));
    }
}
