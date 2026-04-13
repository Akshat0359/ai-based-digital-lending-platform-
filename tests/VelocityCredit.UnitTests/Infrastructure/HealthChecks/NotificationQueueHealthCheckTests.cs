using FluentAssertions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Moq;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Repositories;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Infrastructure.HealthChecks;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.HealthChecks;

[Trait("Category", "Unit")]
[Trait("Feature", "HealthChecks")]
public class NotificationQueueHealthCheckTests
{
    private readonly Mock<IUnitOfWork> _unitOfWork;
    private readonly Mock<INotificationRepository> _notificationRepo;
    private readonly Mock<ILogger<NotificationQueueHealthCheck>> _logger;
    private readonly NotificationQueueHealthCheck _sut;

    public NotificationQueueHealthCheckTests()
    {
        _unitOfWork = new Mock<IUnitOfWork>();
        _notificationRepo = new Mock<INotificationRepository>();
        _unitOfWork.Setup(u => u.Notifications).Returns(_notificationRepo.Object);

        _logger = new Mock<ILogger<NotificationQueueHealthCheck>>();
        _sut = new NotificationQueueHealthCheck(_unitOfWork.Object, _logger.Object);
    }

    private void SetupQueuedCount(int count)
    {
        _notificationRepo
            .Setup(r => r.CountByStatusAsync(
                NotificationStatus.Queued,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(count);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    [InlineData(499)]
    public async Task CheckHealthAsync_Should_ReturnHealthy_When_QueueBelowDegradedThreshold(int count)
    {
        // Arrange
        SetupQueuedCount(count);

        // Act
        var result = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        // Assert
        result.Status.Should().Be(HealthStatus.Healthy);
        result.Data["QueuedNotifications"].Should().Be(count);
    }

    [Theory]
    [InlineData(500)]
    [InlineData(750)]
    [InlineData(999)]
    public async Task CheckHealthAsync_Should_ReturnDegraded_When_QueueAboveDegradedThreshold(int count)
    {
        // Arrange
        SetupQueuedCount(count);

        // Act
        var result = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        // Assert
        result.Status.Should().Be(HealthStatus.Degraded);
        result.Data["QueuedNotifications"].Should().Be(count);
        result.Data["DegradedThreshold"].Should().Be(NotificationQueueHealthCheck.DegradedThreshold);
    }

    [Theory]
    [InlineData(1000)]
    [InlineData(5000)]
    public async Task CheckHealthAsync_Should_ReturnUnhealthy_When_QueueAboveUnhealthyThreshold(int count)
    {
        // Arrange
        SetupQueuedCount(count);

        // Act
        var result = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        // Assert
        result.Status.Should().Be(HealthStatus.Unhealthy);
        result.Data["QueuedNotifications"].Should().Be(count);
        result.Data["UnhealthyThreshold"].Should().Be(NotificationQueueHealthCheck.UnhealthyThreshold);
    }

    [Fact]
    public async Task CheckHealthAsync_Should_ReturnUnhealthy_When_ExceptionIsThrown()
    {
        // Arrange
        _notificationRepo
            .Setup(r => r.CountByStatusAsync(
                NotificationStatus.Queued,
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Database error"));

        // Act
        var result = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        // Assert
        result.Status.Should().Be(HealthStatus.Unhealthy);
        result.Description.Should().Contain("Failed to check notification queue depth");
        result.Exception.Should().BeOfType<InvalidOperationException>();
    }

    [Fact]
    public async Task CheckHealthAsync_Should_IncludeThresholdsInData_When_Healthy()
    {
        // Arrange
        SetupQueuedCount(10);

        // Act
        var result = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        // Assert
        result.Data.Should().ContainKey("DegradedThreshold")
            .WhoseValue.Should().Be(NotificationQueueHealthCheck.DegradedThreshold);
        result.Data.Should().ContainKey("UnhealthyThreshold")
            .WhoseValue.Should().Be(NotificationQueueHealthCheck.UnhealthyThreshold);
    }
}
