using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Payments.Queries;
using VelocityCredit.Contracts.Payments;

namespace VelocityCredit.Application.Payments.Handlers;

/// <summary>Returns the disbursement transfer status for a loan.</summary>
public class GetDisbursementStatusQueryHandler
    : BaseCommandHandler, IRequestHandler<GetDisbursementStatusQuery, Result<DisbursementTransferDto>>
{
    private readonly IUnitOfWork _unitOfWork;

    public GetDisbursementStatusQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<GetDisbursementStatusQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<DisbursementTransferDto>> Handle(
        GetDisbursementStatusQuery request,
        CancellationToken cancellationToken)
    {
        GetCurrentUserId("get disbursement status");

        var transfer = await _unitOfWork.DisbursementTransfers.GetByLoanIdAsync(request.LoanId, cancellationToken);
        if (transfer is null)
            return Result<DisbursementTransferDto>.Failure("Disbursement transfer not found for this loan");

        return Result<DisbursementTransferDto>.Success(transfer.ToDto());
    }
}
