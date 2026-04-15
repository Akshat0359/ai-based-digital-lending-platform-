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
    private readonly Mock<IUnitOfWork> _unitOfWork;
    private readonly Mock<IAdminAuditLogRepository> _auditLogRepo;
    private readonly Mock<ILogger<AuditLogTableGrowthCheck>> _logger;
    private readonly AuditLogTableGrowthCheck _sut;

    public AuditLogTableGrowthCheckTests()
    {
        _unitOfWork = new Mock<IUnitOfWork>();
        _auditLogRepo = new Mock<IAdminAuditLogRepository>();
        _unitOfWork.Setup(u => u.AdminAuditLogs).Returns(_auditLogRepo.Object);

        _logger = new Mock<ILogger<AuditLogTableGrowthCheck>>();
        _sut = new AuditLogTableGrowthCheck(
            _unitOfWork.Object,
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
}
