using MediatR;
using VelocityCredit.Application.Analytics.Commands;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Analytics;

namespace VelocityCredit.Application.Analytics.Handlers;

/// <summary>
/// Stub handler for transaction log uploads.
/// Actual parsing logic will be implemented in Phase 4.
/// </summary>
public class UploadTransactionLogCommandHandler
    : IRequestHandler<UploadTransactionLogCommand, Result<TransactionLogSummaryDto>>
{
    public Task<Result<TransactionLogSummaryDto>> Handle(
        UploadTransactionLogCommand request,
        CancellationToken cancellationToken)
        => Task.FromResult(Result<TransactionLogSummaryDto>.Failure(
            "Transaction log parsing is not yet implemented. File upload infrastructure is ready."));
}
