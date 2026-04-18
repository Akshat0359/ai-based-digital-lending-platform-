using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Payments;
using VelocityCredit.Contracts.Payments;

namespace VelocityCredit.Application.Admin.Queries.Disbursements;

/// <summary>
/// Handler for <see cref="GetDisbursementByIdQuery"/>. Returns an
/// account-number-masked <see cref="DisbursementTransferDto"/>.
/// </summary>
public sealed class GetDisbursementByIdQueryHandler
    : IRequestHandler<GetDisbursementByIdQuery, Result<DisbursementTransferDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<GetDisbursementByIdQueryHandler> _logger;

    public GetDisbursementByIdQueryHandler(
        IUnitOfWork unitOfWork,
        ILogger<GetDisbursementByIdQueryHandler> logger)
    {
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<Result<DisbursementTransferDto>> Handle(
        GetDisbursementByIdQuery request, CancellationToken cancellationToken)
    {
        if (request.DisbursementTransferId == Guid.Empty)
        {
            return Result<DisbursementTransferDto>.Failure("DisbursementTransferId is required.");
        }

        var transfer = await _unitOfWork.DisbursementTransfers.GetByIdAsync(
            request.DisbursementTransferId, cancellationToken);

        if (transfer is null)
        {
            _logger.LogDebug("Disbursement {Id} not found", request.DisbursementTransferId);
            return Result<DisbursementTransferDto>.Failure(
                $"Disbursement {request.DisbursementTransferId} not found.");
        }

        return Result<DisbursementTransferDto>.Success(transfer.ToDto());
    }
}
