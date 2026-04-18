using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Admin.Commands.Retry;

/// <summary>
/// Handler for <see cref="RetryDisbursementCommand"/>.
/// Validates the transfer can be retried, bumps the retry counter via the
/// domain method and persists. The actual re-send to Razorpay Routes is the
/// responsibility of an <c>InitiateDisbursementCommand</c> call against the
/// associated loan (see <c>docs/readiness/01_PAYMENTS_AND_RAZORPAY.md</c>);
/// for the prototype this handler moves the transfer back to
/// <see cref="DisbursementStatus.Initiated"/> so the next disbursement job
/// (or manual re-initiation) picks it up.
/// </summary>
public sealed class RetryDisbursementCommandHandler
    : IRequestHandler<RetryDisbursementCommand, Result<Guid>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<RetryDisbursementCommandHandler> _logger;

    public RetryDisbursementCommandHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<RetryDisbursementCommandHandler> logger)
    {
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<Result<Guid>> Handle(
        RetryDisbursementCommand request, CancellationToken cancellationToken)
    {
        if (request.DisbursementTransferId == Guid.Empty)
        {
            return Result<Guid>.Failure("DisbursementTransferId is required.");
        }

        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            return Result<Guid>.Failure("A retry reason is required.");
        }

        var transfer = await _unitOfWork.DisbursementTransfers.GetByIdAsync(
            request.DisbursementTransferId, cancellationToken);
        if (transfer is null)
        {
            return Result<Guid>.Failure(
                $"Disbursement {request.DisbursementTransferId} not found.");
        }

        if (!transfer.CanRetry())
        {
            return Result<Guid>.Failure(
                $"Disbursement cannot be retried in status '{transfer.Status}' " +
                $"(retries {transfer.RetryCount}/{transfer.MaxRetries}).");
        }

        var adminId = Guid.Empty;
        if (!string.IsNullOrWhiteSpace(_currentUser.UserId)
            && Guid.TryParse(_currentUser.UserId, out var parsed))
        {
            adminId = parsed;
        }
        if (adminId == Guid.Empty)
        {
            return Result<Guid>.Failure("Current admin user could not be resolved.");
        }

        var originalRowVersion = transfer.RowVersion;
        transfer.IncrementRetry(adminId, request.Reason);

        await _unitOfWork.DisbursementTransfers.UpdateAsync(
            transfer, originalRowVersion, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Disbursement {Id} retried by admin {AdminId}; attempt {Count}/{Max}",
            transfer.Id, adminId, transfer.RetryCount, transfer.MaxRetries);

        return Result<Guid>.Success(transfer.Id);
    }
}
