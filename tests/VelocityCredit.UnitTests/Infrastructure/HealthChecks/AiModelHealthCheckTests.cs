using FluentAssertions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Moq;
using VelocityCredit.Application.Abstractions.AI;
using VelocityCredit.Infrastructure.HealthChecks;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.HealthChecks;

[Trait("Category", "Unit")]
[Trait("Feature", "HealthChecks")]
[Trait("Component", "HealthChecks")]
public class AiModelHealthCheckTests
{
    private readonly Mock<IServiceProvider> _serviceProvider;
    private readonly Mock<ILogger<AiModelHealthCheck>> _logger;
    private readonly AiModelHealthCheck _sut;

    public AiModelHealthCheckTests()
    {
        _serviceProvider = new Mock<IServiceProvider>();
        _logger = new Mock<ILogger<AiModelHealthCheck>>();
        _sut = new AiModelHealthCheck(_serviceProvider.Object, _logger.Object);
    }

    private void SetupAllServicesResolved()
    {
        _serviceProvider
            .Setup(sp => sp.GetService(typeof(ICreditScoringService)))
            .Returns(Mock.Of<ICreditScoringService>());
        _serviceProvider
            .Setup(sp => sp.GetService(typeof(ILoanRecommendationService)))
            .Returns(Mock.Of<ILoanRecommendationService>());
        _serviceProvider
            .Setup(sp => sp.GetService(typeof(IAnomalyDetectionService)))
            .Returns(Mock.Of<IAnomalyDetectionService>());
        _serviceProvider
            .Setup(sp => sp.GetService(typeof(IFinancialHealthService)))
            .Returns(Mock.Of<IFinancialHealthService>());
    }

    private void SetupNoServicesResolved()
    {
        _serviceProvider
            .Setup(sp => sp.GetService(It.IsAny<Type>()))
            .Returns((object?)null);
    }

    [Fact]
    public async Task CheckHealthAsync_Should_ReturnHealthy_When_AllServicesResolved()
    {
        // Arrange
        SetupAllServicesResolved();

        // Act
        var result = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        // Assert
        result.Status.Should().Be(HealthStatus.Healthy);
        result.Description.Should().Contain("All AI model services are available");
    }

    [Fact]
    public async Task CheckHealthAsync_Should_ReturnDegraded_When_SomeServicesMissing()
    {
        // Arrange — only CreditScoring and AnomalyDetection resolve
        _serviceProvider
            .Setup(sp => sp.GetService(typeof(ICreditScoringService)))
            .Returns(Mock.Of<ICreditScoringService>());
        _serviceProvider
            .Setup(sp => sp.GetService(typeof(ILoanRecommendationService)))
            .Returns((object?)null);
        _serviceProvider
            .Setup(sp => sp.GetService(typeof(IAnomalyDetectionService)))
            .Returns(Mock.Of<IAnomalyDetectionService>());
        _serviceProvider
            .Setup(sp => sp.GetService(typeof(IFinancialHealthService)))
            .Returns((object?)null);

        // Act
        var result = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        // Assert
        result.Status.Should().Be(HealthStatus.Degraded);
        result.Description.Should().Contain("LoanRecommendation");
        result.Description.Should().Contain("FinancialHealth");
    }

    [Fact]
    public async Task CheckHealthAsync_Should_ReturnUnhealthy_When_NoServicesResolved()
    {
        // Arrange
        SetupNoServicesResolved();

        // Act
        var result = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        // Assert
        result.Status.Should().Be(HealthStatus.Unhealthy);
        result.Description.Should().Contain("All AI model services are unavailable");
    }

    [Fact]
    public async Task CheckHealthAsync_Should_CountAsFailure_When_ServiceResolutionThrows()
    {
        // Arrange — all services throw when resolved
        _serviceProvider
            .Setup(sp => sp.GetService(It.IsAny<Type>()))
            .Throws(new InvalidOperationException("DI error"));

        // Act
        var result = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        // Assert — should not crash, and all four count as failed ⇒ Unhealthy
        result.Status.Should().Be(HealthStatus.Unhealthy);
        result.Description.Should().Contain("CreditScoring");
    }

    [Fact]
    public async Task CheckHealthAsync_Should_ReturnDegraded_When_OneServiceThrows()
    {
        // Arrange — three resolve, one throws
        _serviceProvider
            .Setup(sp => sp.GetService(typeof(ICreditScoringService)))
            .Returns(Mock.Of<ICreditScoringService>());
        _serviceProvider
            .Setup(sp => sp.GetService(typeof(ILoanRecommendationService)))
            .Returns(Mock.Of<ILoanRecommendationService>());
        _serviceProvider
            .Setup(sp => sp.GetService(typeof(IAnomalyDetectionService)))
            .Returns(Mock.Of<IAnomalyDetectionService>());
        _serviceProvider
            .Setup(sp => sp.GetService(typeof(IFinancialHealthService)))
            .Throws(new InvalidOperationException("DI error"));

        // Act
        var result = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        // Assert
        result.Status.Should().Be(HealthStatus.Degraded);
        result.Description.Should().Contain("FinancialHealth");
    }

    [Fact]
    public async Task CheckHealthAsync_Should_IncludeDataDictionary_When_Healthy()
    {
        // Arrange
        SetupAllServicesResolved();

        // Act
        var result = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        // Assert
        result.Data.Should().ContainKey("resolvedServices");
        result.Data.Should().ContainKey("failedServices");
        result.Data["resolvedServices"].Should().BeOfType<string>()
            .Which.Should().Contain("CreditScoring");
    }
}
