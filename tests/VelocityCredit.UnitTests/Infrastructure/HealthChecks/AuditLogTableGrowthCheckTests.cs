using FluentAssertions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Moq;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Repositories.Admin;
using VelocityCredit.Infrastructure.HealthChecks;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.HealthChecks;

[Trait("Category", "Unit")]
[Trait("Feature", "HealthChecks")]
public class AuditLogTableGrowthCheckTests
{
    private static readonly DateTime FixedUtcNow = new(2025, 6, 15, 12, 0, 0, DateTimeKind.Utc);

    private readonly Mock<IUnitOfWork> _unitOfWork;
    private readonly Mock<IAdminAuditLogRepository> _auditLogRepo;
    private readonly Mock<ITimeProvider> _timeProvider;
    private readonly Mock<ILogger<AuditLogTableGrowthCheck>> _logger;
    private readonly AuditLogTableGrowthCheck _sut;

    public AuditLogTableGrowthCheckTests()
    {
        _unitOfWork = new Mock<IUnitOfWork>();
        _auditLogRepo = new Mock<IAdminAuditLogRepository>();
        _unitOfWork.Setup(u => u.AdminAuditLogs).Returns(_auditLogRepo.Object);

        _timeProvider = new Mock<ITimeProvider>();
        _timeProvider.Setup(t => t.UtcNow).Returns(FixedUtcNow);

        _logger = new Mock<ILogger<AuditLogTableGrowthCheck>>();
        _sut = new AuditLogTableGrowthCheck(
            _unitOfWork.Object,
            _timeProvider.Object,
            _logger.Object);
    }

    private void SetupRowCount(long count)
    {
        _auditLogRepo
            .Setup(r => r.GetCountAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(count);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(100_000L)]
    [InlineData(499_999L)]
    public async Task CheckHealthAsync_Should_ReturnHealthy_When_CountBelowDegradedThreshold(
        long count)
    {
        // Arrange
        SetupRowCount(count);

        // Act
        var result = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        // Assert
        result.Status.Should().Be(HealthStatus.Healthy);
        result.Data["RowCount"].Should().Be(count);
    }

    [Theory]
    [InlineData(500_000L)]
    [InlineData(750_000L)]
    [InlineData(999_999L)]
    public async Task CheckHealthAsync_Should_ReturnDegraded_When_CountAboveDegradedThreshold(
        long count)
    {
        // Arrange
        SetupRowCount(count);

        // Act
        var result = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        // Assert
        result.Status.Should().Be(HealthStatus.Degraded);
        result.Data["RowCount"].Should().Be(count);
        result.Data["DegradedThreshold"].Should().Be(AuditLogTableGrowthCheck.DegradedThreshold);
    }

    [Theory]
    [InlineData(1_000_000L)]
    [InlineData(2_000_000L)]
    public async Task CheckHealthAsync_Should_ReturnUnhealthy_When_CountAboveUnhealthyThreshold(
        long count)
    {
        // Arrange
        SetupRowCount(count);

        // Act
        var result = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        // Assert
        result.Status.Should().Be(HealthStatus.Unhealthy);
        result.Data["RowCount"].Should().Be(count);
        result.Data["UnhealthyThreshold"].Should().Be(AuditLogTableGrowthCheck.UnhealthyThreshold);
    }

    [Fact]
    public async Task CheckHealthAsync_Should_ReturnUnhealthy_When_ExceptionIsThrown()
    {
        // Arrange
        _auditLogRepo
            .Setup(r => r.GetCountAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Database error"));

        // Act
        var result = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        // Assert
        result.Status.Should().Be(HealthStatus.Unhealthy);
        result.Description.Should().Contain("Failed to check audit log table growth");
        result.Exception.Should().BeOfType<InvalidOperationException>();
    }

    [Fact]
    public async Task CheckHealthAsync_Should_IncludeThresholdsInData_When_Healthy()
    {
        // Arrange
        SetupRowCount(0);

        // Act
        var result = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        // Assert
        result.Data.Should().ContainKey("RowCount")
            .WhoseValue.Should().Be(0L);
        result.Data.Should().ContainKey("DegradedThreshold")
            .WhoseValue.Should().Be(AuditLogTableGrowthCheck.DegradedThreshold);
        result.Data.Should().ContainKey("UnhealthyThreshold")
            .WhoseValue.Should().Be(AuditLogTableGrowthCheck.UnhealthyThreshold);
    }

    [Fact]
    public async Task CheckHealthAsync_Should_CacheRowCount_Within_CacheDuration()
    {
        // Arrange — first call returns 100, second call returns 999999
        var callCount = 0;
        _auditLogRepo
            .Setup(r => r.GetCountAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => callCount++ == 0 ? 100L : 999_999L);

        // Act — call twice within cache window (time stays the same)
        var result1 = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);
        var result2 = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        // Assert — both should use the cached value of 100
        result1.Data["RowCount"].Should().Be(100L);
        result2.Data["RowCount"].Should().Be(100L);
        _auditLogRepo.Verify(
            r => r.GetCountAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CheckHealthAsync_Should_RefreshCache_After_CacheDuration()
    {
        // Arrange
        var callCount = 0;
        _auditLogRepo
            .Setup(r => r.GetCountAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => callCount++ == 0 ? 100L : 600_000L);

        // Act — first call fills cache
        var result1 = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        // Advance time past the cache window
        _timeProvider.Setup(t => t.UtcNow).Returns(
            FixedUtcNow.AddSeconds(AuditLogTableGrowthCheck.CacheDurationSeconds + 1));

        var result2 = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        // Assert — second call should have refreshed and gotten the new value
        result1.Data["RowCount"].Should().Be(100L);
        result1.Status.Should().Be(HealthStatus.Healthy);
        result2.Data["RowCount"].Should().Be(600_000L);
        result2.Status.Should().Be(HealthStatus.Degraded);
        _auditLogRepo.Verify(
            r => r.GetCountAsync(It.IsAny<CancellationToken>()), Times.Exactly(2));
    }
}
