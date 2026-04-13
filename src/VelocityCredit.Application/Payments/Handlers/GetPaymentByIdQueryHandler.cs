using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Payments.Queries;
using VelocityCredit.Contracts.Payments;

namespace VelocityCredit.Application.Payments.Handlers;

/// <summary>Returns full detail for a single payment including status history.</summary>
public class GetPaymentByIdQueryHandler
    : BaseCommandHandler, IRequestHandler<GetPaymentByIdQuery, Result<PaymentDetailDto>>
{
    private readonly IUnitOfWork _unitOfWork;

    public GetPaymentByIdQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<GetPaymentByIdQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<PaymentDetailDto>> Handle(
        GetPaymentByIdQuery request,
        CancellationToken cancellationToken)
    {
        GetCurrentUserId("get payment by id");

        var payment = await _unitOfWork.Payments.GetByIdWithHistoryAsync(request.PaymentId, cancellationToken);
        if (payment is null)
            return Result<PaymentDetailDto>.Failure("Payment not found");

        return Result<PaymentDetailDto>.Success(payment.ToDetailDto());
    }
}
