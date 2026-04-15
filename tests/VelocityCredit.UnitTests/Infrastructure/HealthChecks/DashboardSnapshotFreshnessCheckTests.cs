using FluentAssertions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Moq;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Repositories.Admin;
using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Infrastructure.HealthChecks;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.HealthChecks;

[Trait("Category", "Unit")]
[Trait("Feature", "HealthChecks")]
public class DashboardSnapshotFreshnessCheckTests
{
    private static readonly DateTime FixedUtcNow = new(2025, 6, 15, 12, 0, 0, DateTimeKind.Utc);

    private readonly Mock<IUnitOfWork> _unitOfWork;
    private readonly Mock<IDashboardSnapshotRepository> _snapshotRepo;
    private readonly Mock<ITimeProvider> _timeProvider;
    private readonly Mock<ILogger<DashboardSnapshotFreshnessCheck>> _logger;
    private readonly DashboardSnapshotFreshnessCheck _sut;

    public DashboardSnapshotFreshnessCheckTests()
    {
        _unitOfWork = new Mock<IUnitOfWork>();
        _snapshotRepo = new Mock<IDashboardSnapshotRepository>();
        _unitOfWork.Setup(u => u.DashboardSnapshots).Returns(_snapshotRepo.Object);

        _timeProvider = new Mock<ITimeProvider>();
        _timeProvider.Setup(t => t.UtcNow).Returns(FixedUtcNow);

        _logger = new Mock<ILogger<DashboardSnapshotFreshnessCheck>>();
        _sut = new DashboardSnapshotFreshnessCheck(
            _unitOfWork.Object,
            _timeProvider.Object,
            _logger.Object);
    }

    private static DashboardSnapshot CreateSnapshotWithAge(double ageHours)
    {
        var snapshot = DashboardSnapshot.Create(DateOnly.FromDateTime(FixedUtcNow));
        var generatedAt = new DateTimeOffset(FixedUtcNow.AddHours(-ageHours), TimeSpan.Zero);
        typeof(DashboardSnapshot)
            .GetProperty(nameof(DashboardSnapshot.GeneratedAt))!
            .SetValue(snapshot, generatedAt);
        return snapshot;
    }

    private void SetupSnapshot(DashboardSnapshot? snapshot)
    {
        _snapshotRepo
            .Setup(r => r.GetLatestAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(snapshot);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(12)]
    [InlineData(23.9)]
    public async Task CheckHealthAsync_Should_ReturnHealthy_When_SnapshotIsFresh(double ageHours)
    {
        // Arrange
        SetupSnapshot(CreateSnapshotWithAge(ageHours));

        // Act
        var result = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        // Assert
        result.Status.Should().Be(HealthStatus.Healthy);
        result.Data["SnapshotExists"].Should().Be(true);
    }

    [Fact]
    public async Task CheckHealthAsync_Should_ReturnDegraded_When_NoSnapshotExists()
    {
        // Arrange
        SetupSnapshot(null);

        // Act
        var result = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        // Assert
        result.Status.Should().Be(HealthStatus.Degraded);
        result.Data["SnapshotExists"].Should().Be(false);
    }

    [Theory]
    [InlineData(24)]
    [InlineData(48)]
    [InlineData(71.9)]
    public async Task CheckHealthAsync_Should_ReturnDegraded_When_SnapshotIsStale(double ageHours)
    {
        // Arrange
        SetupSnapshot(CreateSnapshotWithAge(ageHours));

        // Act
        var result = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        // Assert
        result.Status.Should().Be(HealthStatus.Degraded);
        result.Data["SnapshotExists"].Should().Be(true);
    }

    [Theory]
    [InlineData(72)]
    [InlineData(100)]
    public async Task CheckHealthAsync_Should_ReturnUnhealthy_When_SnapshotIsCriticallyStale(
        double ageHours)
    {
        // Arrange
        SetupSnapshot(CreateSnapshotWithAge(ageHours));

        // Act
        var result = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        // Assert
        result.Status.Should().Be(HealthStatus.Unhealthy);
        result.Data["SnapshotExists"].Should().Be(true);
    }

    [Fact]
    public async Task CheckHealthAsync_Should_ReturnUnhealthy_When_ExceptionIsThrown()
    {
        // Arrange
        _snapshotRepo
            .Setup(r => r.GetLatestAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Database error"));

        // Act
        var result = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        // Assert
        result.Status.Should().Be(HealthStatus.Unhealthy);
        result.Description.Should().Contain("Failed to check dashboard snapshot freshness");
        result.Exception.Should().BeOfType<InvalidOperationException>();
    }

    [Fact]
    public async Task CheckHealthAsync_Should_IncludeThresholdsInData()
    {
        // Arrange
        SetupSnapshot(CreateSnapshotWithAge(0));

        // Act
        var result = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        // Assert
        result.Data.Should().ContainKey("StaleThresholdHours")
            .WhoseValue.Should().Be(DashboardSnapshotFreshnessCheck.StaleThresholdHours);
        result.Data.Should().ContainKey("UnhealthyThresholdHours")
            .WhoseValue.Should().Be(DashboardSnapshotFreshnessCheck.UnhealthyThresholdHours);
    }
}
