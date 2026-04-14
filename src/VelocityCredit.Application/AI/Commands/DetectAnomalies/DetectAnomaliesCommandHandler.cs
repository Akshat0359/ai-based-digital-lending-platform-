using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.AI;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.AI;
using VelocityCredit.Domain.Entities.AI;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Domain.ValueObjects;

namespace VelocityCredit.Application.AI.Commands.DetectAnomalies;

public class DetectAnomaliesCommandHandler
    : BaseCommandHandler,
      IRequestHandler<DetectAnomaliesCommand, Result<AnomalyDetectionResponseDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IAnomalyDetectionService _anomalyService;

    public DetectAnomaliesCommandHandler(
        IUnitOfWork unitOfWork,
        IAnomalyDetectionService anomalyService,
        ICurrentUser currentUser,
        ILogger<DetectAnomaliesCommandHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
        _anomalyService = anomalyService;
    }

    public async Task<Result<AnomalyDetectionResponseDto>> Handle(
        DetectAnomaliesCommand request,
        CancellationToken cancellationToken)
    {
        // 1. Validate borrower exists
        var borrower = await _unitOfWork.Borrowers.GetByIdAsync(
            request.BorrowerId, cancellationToken);
        if (borrower is null)
            return Result<AnomalyDetectionResponseDto>.Failure("Borrower not found.");

        // 2. Build placeholder features (real implementation would load transactions)
        var transactions = new List<TransactionFeatures>();

        // If insufficient data, return message
        if (transactions.Count < 10)
        {
            return Result<AnomalyDetectionResponseDto>.Success(
                new AnomalyDetectionResponseDto
                {
                    BorrowerId = request.BorrowerId,
                    TotalTransactionsAnalyzed = transactions.Count,
                    AnomaliesDetected = 0,
                    AnomalyRate = 0,
                    Alerts = []
                });
        }

        // 3. Call ML service
        var result = await _anomalyService.DetectAnomaliesAsync(
            transactions, cancellationToken);

        // 4. Check active alert limit
        var activeAlertCount = await _unitOfWork.AnomalyAlerts
            .GetActiveCountByBorrowerIdAsync(request.BorrowerId, cancellationToken);

        // 5. Create alert entities for anomalies
        var alerts = new List<AnomalyAlert>();
        foreach (var anomaly in result.Anomalies.Where(a => a.IsAnomaly))
        {
            if (activeAlertCount + alerts.Count >= 100)
                break;

            var alert = new AnomalyAlert
            {
                BorrowerId = request.BorrowerId,
                AlertType = AnomalyAlertType.SpendingAnomaly,
                Title = "Unusual transaction detected",
                Description = anomaly.Reason,
                DetectedAt = DateTimeOffset.UtcNow,
                ModelVersion = "anomaly_detection_v1"
            };
            alert.SetAnomalyScore(anomaly.AnomalyScore);
            alerts.Add(alert);
        }

        if (alerts.Count > 0)
            await _unitOfWork.AnomalyAlerts.AddRangeAsync(alerts, cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<AnomalyDetectionResponseDto>.Success(
            new AnomalyDetectionResponseDto
            {
                BorrowerId = request.BorrowerId,
                TotalTransactionsAnalyzed = result.TotalTransactionsAnalyzed,
                AnomaliesDetected = alerts.Count,
                AnomalyRate = result.AnomalyRate,
                Alerts = alerts.Select(a => new AnomalyAlertDto
                {
                    Id = a.Id,
                    AlertType = a.AlertType.ToString(),
                    Severity = a.Severity.ToString(),
                    Title = a.Title,
                    Description = a.Description,
                    AnomalyScore = a.AnomalyScore,
                    Status = a.Status.ToString(),
                    DetectedAt = a.DetectedAt
                }).ToList()
            });
    }
}
