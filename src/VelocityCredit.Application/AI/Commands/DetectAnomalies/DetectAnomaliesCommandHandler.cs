using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.AI;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.AI;
using VelocityCredit.Domain.Entities.AI;
using VelocityCredit.Domain.Entities.Analytics;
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
        // 1. Authenticate and resolve borrower
        var userId = GetCurrentUserId("detect anomalies");
        var borrower = await _unitOfWork.Borrowers.GetByUserIdAsync(userId, cancellationToken);
        if (borrower is null || borrower.Id != request.BorrowerId)
            return Result<AnomalyDetectionResponseDto>.Failure("Borrower not found.");

        // 2. Load transaction records
        var transactionFeatures = await LoadTransactionFeaturesAsync(
            request.BorrowerId, request.TransactionLogId, cancellationToken);

        // If insufficient data, return informative response
        if (transactionFeatures.Count < 10)
        {
            return Result<AnomalyDetectionResponseDto>.Success(
                new AnomalyDetectionResponseDto
                {
                    BorrowerId = request.BorrowerId,
                    TotalTransactionsAnalyzed = transactionFeatures.Count,
                    AnomaliesDetected = 0,
                    AnomalyRate = 0,
                    Alerts = []
                });
        }

        // 3. Call ML service
        var result = await _anomalyService.DetectAnomaliesAsync(
            transactionFeatures, cancellationToken);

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

    private async Task<List<TransactionFeatures>> LoadTransactionFeaturesAsync(
        Guid borrowerId,
        Guid? transactionLogId,
        CancellationToken cancellationToken)
    {
        if (!transactionLogId.HasValue)
            return [];

        var log = await _unitOfWork.TransactionLogs
            .GetByIdWithRecordsAsync(transactionLogId.Value, cancellationToken);

        if (log is null)
            return [];

        return MapToTransactionFeatures(log.TransactionRecords);
    }

    private static List<TransactionFeatures> MapToTransactionFeatures(
        IEnumerable<TransactionRecord> records)
    {
        var recordList = records.ToList();
        if (recordList.Count == 0) return [];

        var avgAmount = recordList.Average(r => (double)r.Amount);
        var stdDev = recordList.Count > 1
            ? Math.Sqrt(recordList.Sum(r => Math.Pow((double)r.Amount - avgAmount, 2))
                        / (recordList.Count - 1))
            : 1.0;

        var firstDate = recordList.Min(r => r.TransactionDate);

        // TransactionRecord has date and amount but not time-of-day or channel,
        // so those features use defaults (Hour=12, IsNight=false, ChannelEncoded=0).
        return recordList.Select(r => new TransactionFeatures(
            Amount: r.Amount,
            AmountZScore: stdDev > 0
                ? (float)(((double)r.Amount - avgAmount) / stdDev)
                : 0f,
            Hour: 12,
            DayOfWeek: (int)r.TransactionDate.DayOfWeek,
            IsNight: false,
            TransactionCount24h: recordList.Count(other =>
                other.TransactionDate == r.TransactionDate),
            ChannelEncoded: 0,
            DaysSinceFirstTransaction: r.TransactionDate.DayNumber - firstDate.DayNumber
        )).ToList();
    }
}
