using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.AI;

namespace VelocityCredit.Application.AI.Queries.GetAiDashboard;

public class GetAiDashboardQueryHandler
    : IRequestHandler<GetAiDashboardQuery, Result<AiDashboardResponseDto>>
{
    private readonly ILogger<GetAiDashboardQueryHandler> _logger;

    public GetAiDashboardQueryHandler(ILogger<GetAiDashboardQueryHandler> logger)
    {
        _logger = logger;
    }

    public Task<Result<AiDashboardResponseDto>> Handle(
        GetAiDashboardQuery request,
        CancellationToken cancellationToken)
    {
        _logger.LogInformation("Admin requested AI dashboard data");

        // Return placeholder data — real implementation will query model registry
        var dashboard = new AiDashboardResponseDto
        {
            Models =
            [
                new ModelStatusDto
                {
                    Name = "credit_scoring",
                    Version = "v1",
                    Status = "Active",
                    TotalPredictions = 0,
                    AverageInferenceMs = 0
                },
                new ModelStatusDto
                {
                    Name = "loan_recommendation",
                    Version = "v1",
                    Status = "Active",
                    TotalPredictions = 0,
                    AverageInferenceMs = 0
                },
                new ModelStatusDto
                {
                    Name = "anomaly_detection",
                    Version = "v1",
                    Status = "Active",
                    TotalPredictions = 0,
                    AverageInferenceMs = 0
                },
                new ModelStatusDto
                {
                    Name = "financial_health",
                    Version = "v3",
                    Status = "Active",
                    TotalPredictions = 0,
                    AverageInferenceMs = 0
                }
            ],
            ChatbotUsage = new ChatbotUsageDto(),
            RecentAlerts = new AlertSummaryDto()
        };

        return Task.FromResult(Result<AiDashboardResponseDto>.Success(dashboard));
    }
}
