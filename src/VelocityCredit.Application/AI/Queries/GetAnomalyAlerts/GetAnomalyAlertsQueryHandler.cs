using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.AI;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.AI.Queries.GetAnomalyAlerts;

public class GetAnomalyAlertsQueryHandler
    : BaseCommandHandler,
      IRequestHandler<GetAnomalyAlertsQuery, Result<List<AnomalyAlertDto>>>
{
    private readonly IUnitOfWork _unitOfWork;

    public GetAnomalyAlertsQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<GetAnomalyAlertsQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<List<AnomalyAlertDto>>> Handle(
        GetAnomalyAlertsQuery request,
        CancellationToken cancellationToken)
    {
        // Authenticate and resolve borrower
        var userId = GetCurrentUserId("get anomaly alerts");
        var borrower = await _unitOfWork.Borrowers.GetByUserIdAsync(userId, cancellationToken);
        if (borrower is null || borrower.Id != request.BorrowerId)
            return Result<List<AnomalyAlertDto>>.Failure("Borrower not found.");

        AlertStatus? statusFilter = null;
        if (!string.IsNullOrEmpty(request.StatusFilter) &&
            Enum.TryParse<AlertStatus>(request.StatusFilter, true, out var parsed))
        {
            statusFilter = parsed;
        }

        var alerts = await _unitOfWork.AnomalyAlerts
            .GetByBorrowerIdAsync(request.BorrowerId, statusFilter,
                request.Page, request.PageSize, cancellationToken);

        var dtos = alerts.Select(a => new AnomalyAlertDto
        {
            Id = a.Id,
            AlertType = a.AlertType.ToString(),
            Severity = a.Severity.ToString(),
            Title = a.Title,
            Description = a.Description,
            AnomalyScore = a.AnomalyScore,
            TransactionRecordId = a.TransactionRecordId,
            Status = a.Status.ToString(),
            DetectedAt = a.DetectedAt
        }).ToList();

        return Result<List<AnomalyAlertDto>>.Success(dtos);
    }
}
