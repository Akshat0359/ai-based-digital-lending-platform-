using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.AI;

namespace VelocityCredit.Application.AI.Queries.GetAiDashboard;

public class GetAiDashboardQueryHandler
    : IRequestHandler<GetAiDashboardQuery, Result<AiDashboardResponseDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<GetAiDashboardQueryHandler> _logger;

    public GetAiDashboardQueryHandler(
        IUnitOfWork unitOfWork,
        ILogger<GetAiDashboardQueryHandler> logger)
    {
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<Result<AiDashboardResponseDto>> Handle(
        GetAiDashboardQuery request,
        CancellationToken cancellationToken)
    {
        _logger.LogInformation("Admin requested AI dashboard data");

        // Total credit-scoring predictions = total credit assessments in the system.
        // Other model totals are not yet backed by telemetry; return 0 until the
        // model registry + prediction audit pipeline is wired up (Phase 5).
        var (_, totalCreditAssessments) = await _unitOfWork.CreditAssessments
            .GetAllPagedAsync(page: 1, pageSize: 1, cancellationToken);

        var dashboard = new AiDashboardResponseDto
        {
            Models =
            [
                new ModelStatusDto
                {
                    Name = "credit_scoring",
                    Version = "v1",
                    Status = "Active",
                    TotalPredictions = totalCreditAssessments,
                    AverageInferenceMs = 0,
                },
                new ModelStatusDto
                {
                    Name = "loan_recommendation",
                    Version = "v1",
                    Status = "Active",
                    TotalPredictions = 0,
                    AverageInferenceMs = 0,
                },
                new ModelStatusDto
                {
                    Name = "anomaly_detection",
                    Version = "v1",
                    Status = "Active",
                    TotalPredictions = 0,
                    AverageInferenceMs = 0,
                },
                new ModelStatusDto
                {
                    Name = "financial_health",
                    Version = "v3",
                    Status = "Active",
                    TotalPredictions = 0,
                    AverageInferenceMs = 0,
                }
            ],
            ChatbotUsage = new ChatbotUsageDto(),
            RecentAlerts = new AlertSummaryDto(),
        };

        return Result<AiDashboardResponseDto>.Success(dashboard);
    }
}

