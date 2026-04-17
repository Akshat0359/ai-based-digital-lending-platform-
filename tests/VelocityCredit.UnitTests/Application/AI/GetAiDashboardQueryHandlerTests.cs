using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Repositories.AI;
using VelocityCredit.Application.AI.Queries.GetAiDashboard;
using VelocityCredit.Domain.Entities.AI;
using Xunit;

namespace VelocityCredit.UnitTests.Application.AI;

[Trait("Category", "Unit")]
[Trait("Feature", "AI")]
public class GetAiDashboardQueryHandlerTests
{
    [Fact]
    public async Task Handle_AggregatesCountsFromEveryAiModule()
    {
        // Arrange
        var creditRepo = new Mock<ICreditAssessmentRepository>();
        creditRepo.Setup(r => r.GetAllPagedAsync(1, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync((new List<CreditAssessment>(), 42));

        var recRepo = new Mock<ILoanRecommendationRepository>();
        recRepo.Setup(r => r.GetTotalCountAsync(It.IsAny<CancellationToken>())).ReturnsAsync(7);

        var healthRepo = new Mock<IFinancialHealthAssessmentRepository>();
        healthRepo.Setup(r => r.GetTotalCountAsync(It.IsAny<CancellationToken>())).ReturnsAsync(11);

        var alertRepo = new Mock<IAnomalyAlertRepository>();
        alertRepo.Setup(r => r.GetTotalActiveCountAsync(It.IsAny<CancellationToken>())).ReturnsAsync(9);
        alertRepo.Setup(r => r.GetActiveCountsBySeverityAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync((High: 3, Medium: 4, Low: 2));

        var chatRepo = new Mock<IChatConversationRepository>();
        chatRepo.Setup(r => r.GetTotalConversationCountAsync(It.IsAny<CancellationToken>())).ReturnsAsync(15);
        chatRepo.Setup(r => r.GetTotalMessageCountAsync(It.IsAny<CancellationToken>())).ReturnsAsync(123);

        var uow = new Mock<IUnitOfWork>();
        uow.SetupGet(x => x.CreditAssessments).Returns(creditRepo.Object);
        uow.SetupGet(x => x.LoanRecommendations).Returns(recRepo.Object);
        uow.SetupGet(x => x.FinancialHealthAssessments).Returns(healthRepo.Object);
        uow.SetupGet(x => x.AnomalyAlerts).Returns(alertRepo.Object);
        uow.SetupGet(x => x.ChatConversations).Returns(chatRepo.Object);

        var sut = new GetAiDashboardQueryHandler(
            uow.Object,
            Mock.Of<ILogger<GetAiDashboardQueryHandler>>());

        // Act
        var result = await sut.Handle(new GetAiDashboardQuery(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var models = result.Value!.Models;
        models.Single(m => m.Name == "credit_scoring").TotalPredictions.Should().Be(42);
        models.Single(m => m.Name == "loan_recommendation").TotalPredictions.Should().Be(7);
        models.Single(m => m.Name == "financial_health").TotalPredictions.Should().Be(11);
        models.Single(m => m.Name == "anomaly_detection").TotalPredictions.Should().Be(9);

        result.Value.ChatbotUsage.TotalConversations.Should().Be(15);
        result.Value.ChatbotUsage.TotalMessages.Should().Be(123);

        result.Value.RecentAlerts.TotalActiveAlerts.Should().Be(9);
        result.Value.RecentAlerts.HighSeverity.Should().Be(3);
        result.Value.RecentAlerts.MediumSeverity.Should().Be(4);
        result.Value.RecentAlerts.LowSeverity.Should().Be(2);
    }
}
