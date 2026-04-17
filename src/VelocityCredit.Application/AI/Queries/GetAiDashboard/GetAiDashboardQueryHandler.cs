using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.AI;

namespace VelocityCredit.Application.AI.Queries.GetAiDashboard;

/// <summary>
/// Builds the admin AI dashboard by aggregating live counts from every
/// AI module (credit scoring, loan recommendations, anomaly detection,
/// financial health, chatbot). See GAP_03 §2.4 and GAP_05 §3.5.
/// </summary>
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

        // Model usage counts — one call per module.
        var totalCreditAssessments = await _unitOfWork.CreditAssessments
            .GetTotalCountAsync(cancellationToken);

        var totalLoanRecommendations = await _unitOfWork.LoanRecommendations
            .GetTotalCountAsync(cancellationToken);

        var totalFinancialHealthAssessments = await _unitOfWork.FinancialHealthAssessments
            .GetTotalCountAsync(cancellationToken);

        // Anomaly detection predictions are not directly tracked; the number
        // of persisted alerts is a reasonable proxy for model usage. The
        // severity buckets already partition all active alerts, so the total
        // is their sum — avoid a second round-trip.
        var severityCounts = await _unitOfWork.AnomalyAlerts
            .GetActiveCountsBySeverityAsync(cancellationToken);
        var activeAlerts = severityCounts.High + severityCounts.Medium + severityCounts.Low;

        // Chatbot stats.
        var totalConversations = await _unitOfWork.ChatConversations
            .GetTotalConversationCountAsync(cancellationToken);
        var totalMessages = await _unitOfWork.ChatConversations
            .GetTotalMessageCountAsync(cancellationToken);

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
                    TotalPredictions = totalLoanRecommendations,
                    AverageInferenceMs = 0,
                },
                new ModelStatusDto
                {
                    Name = "anomaly_detection",
                    Version = "v1",
                    Status = "Active",
                    TotalPredictions = activeAlerts,
                    AverageInferenceMs = 0,
                },
                new ModelStatusDto
                {
                    Name = "financial_health",
                    Version = "v3",
                    Status = "Active",
                    TotalPredictions = totalFinancialHealthAssessments,
                    AverageInferenceMs = 0,
                },
            ],
            ChatbotUsage = new ChatbotUsageDto
            {
                TotalConversations = totalConversations,
                TotalMessages = totalMessages,
            },
            RecentAlerts = new AlertSummaryDto
            {
                TotalActiveAlerts = activeAlerts,
                HighSeverity = severityCounts.High,
                MediumSeverity = severityCounts.Medium,
                LowSeverity = severityCounts.Low,
            },
        };

        return Result<AiDashboardResponseDto>.Success(dashboard);
    }
}
