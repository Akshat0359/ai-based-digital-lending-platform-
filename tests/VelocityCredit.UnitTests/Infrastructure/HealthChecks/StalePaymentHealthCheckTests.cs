using FluentAssertions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Moq;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Repositories.Payments;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Infrastructure.HealthChecks;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.HealthChecks;

[Trait("Category", "Unit")]
[Trait("Feature", "HealthChecks")]
public class StalePaymentHealthCheckTests
{
    private static readonly DateTime FixedUtcNow = new(2025, 6, 15, 12, 0, 0, DateTimeKind.Utc);

    private readonly Mock<IUnitOfWork> _unitOfWork;
    private readonly Mock<IPaymentRepository> _paymentRepo;
    private readonly Mock<ITimeProvider> _timeProvider;
    private readonly Mock<ILogger<StalePaymentHealthCheck>> _logger;
    private readonly StalePaymentHealthCheck _sut;

    public StalePaymentHealthCheckTests()
    {
        _unitOfWork = new Mock<IUnitOfWork>();
        _paymentRepo = new Mock<IPaymentRepository>();
        _unitOfWork.Setup(u => u.Payments).Returns(_paymentRepo.Object);

        _timeProvider = new Mock<ITimeProvider>();
        _timeProvider.Setup(t => t.UtcNow).Returns(FixedUtcNow);

        _logger = new Mock<ILogger<StalePaymentHealthCheck>>();
        _sut = new StalePaymentHealthCheck(
            _unitOfWork.Object,
            _timeProvider.Object,
            _logger.Object);
    }

    private void SetupStaleCount(int count)
    {
        _paymentRepo
            .Setup(r => r.CountByStatusBeforeAsync(
                PaymentStatus.Initiated,
                It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(count);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(9)]
    public async Task CheckHealthAsync_Should_ReturnHealthy_When_StaleCountBelowDegradedThreshold(int count)
    {
        // Arrange
        SetupStaleCount(count);

        // Act
        var result = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        // Assert
        result.Status.Should().Be(HealthStatus.Healthy);
        result.Data["StalePayments"].Should().Be(count);
    }

    [Theory]
    [InlineData(10)]
    [InlineData(15)]
    [InlineData(19)]
    public async Task CheckHealthAsync_Should_ReturnDegraded_When_StaleCountAboveDegradedThreshold(int count)
    {
        // Arrange
        SetupStaleCount(count);

        // Act
        var result = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        // Assert
        result.Status.Should().Be(HealthStatus.Degraded);
        result.Data["StalePayments"].Should().Be(count);
        result.Data["DegradedThreshold"].Should().Be(StalePaymentHealthCheck.DegradedThreshold);
    }

    [Theory]
    [InlineData(20)]
    [InlineData(100)]
    public async Task CheckHealthAsync_Should_ReturnUnhealthy_When_StaleCountAboveUnhealthyThreshold(int count)
    {
        // Arrange
        SetupStaleCount(count);

        // Act
        var result = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        // Assert
        result.Status.Should().Be(HealthStatus.Unhealthy);
        result.Data["StalePayments"].Should().Be(count);
        result.Data["UnhealthyThreshold"].Should().Be(StalePaymentHealthCheck.UnhealthyThreshold);
    }

    [Fact]
    public async Task CheckHealthAsync_Should_ReturnUnhealthy_When_ExceptionIsThrown()
    {
        // Arrange
        _paymentRepo
            .Setup(r => r.CountByStatusBeforeAsync(
                PaymentStatus.Initiated,
                It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Database error"));

        // Act
        var result = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        // Assert
        result.Status.Should().Be(HealthStatus.Unhealthy);
        result.Description.Should().Contain("Failed to check for stale payments");
        result.Exception.Should().BeOfType<InvalidOperationException>();
    }

    [Fact]
    public async Task CheckHealthAsync_Should_UseCutoffBasedOnStaleThresholdMinutes()
    {
        // Arrange
        var expectedCutoff = FixedUtcNow.AddMinutes(-StalePaymentHealthCheck.StaleThresholdMinutes);
        SetupStaleCount(0);

        // Act
        await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        // Assert
        _paymentRepo.Verify(r => r.CountByStatusBeforeAsync(
            PaymentStatus.Initiated,
            expectedCutoff,
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CheckHealthAsync_Should_IncludeThresholdsInData_When_Healthy()
    {
        // Arrange
        SetupStaleCount(0);

        // Act
        var result = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        // Assert
        result.Data.Should().ContainKey("StaleThresholdMinutes")
            .WhoseValue.Should().Be(StalePaymentHealthCheck.StaleThresholdMinutes);
        result.Data.Should().ContainKey("DegradedThreshold")
            .WhoseValue.Should().Be(StalePaymentHealthCheck.DegradedThreshold);
        result.Data.Should().ContainKey("UnhealthyThreshold")
            .WhoseValue.Should().Be(StalePaymentHealthCheck.UnhealthyThreshold);
    }
}
