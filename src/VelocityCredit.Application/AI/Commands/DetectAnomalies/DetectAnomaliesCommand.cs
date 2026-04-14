using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.AI;

namespace VelocityCredit.Application.AI.Commands.DetectAnomalies;

/// <summary>
/// Command to run anomaly detection on a borrower's transactions.
/// Creates AnomalyAlert entities for detected anomalies.
/// </summary>
public record DetectAnomaliesCommand(
    Guid BorrowerId,
    Guid? TransactionLogId
) : IRequest<Result<AnomalyDetectionResponseDto>>;
