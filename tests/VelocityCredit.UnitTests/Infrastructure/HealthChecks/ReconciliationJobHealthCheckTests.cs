using FluentAssertions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Moq;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Repositories.Admin;
using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Infrastructure.HealthChecks;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.HealthChecks;

[Trait("Category", "Unit")]
[Trait("Feature", "HealthChecks")]
public class ReconciliationJobHealthCheckTests
{
    private static readonly DateTime FixedUtcNow = new(2025, 6, 15, 12, 0, 0, DateTimeKind.Utc);

    private readonly Mock<IUnitOfWork> _unitOfWork;
    private readonly Mock<IReconciliationReportRepository> _reportRepo;
    private readonly Mock<ITimeProvider> _timeProvider;
    private readonly Mock<ILogger<ReconciliationJobHealthCheck>> _logger;
    private readonly ReconciliationJobHealthCheck _sut;

    public ReconciliationJobHealthCheckTests()
    {
        _unitOfWork = new Mock<IUnitOfWork>();
        _reportRepo = new Mock<IReconciliationReportRepository>();
        _unitOfWork.Setup(u => u.ReconciliationReports).Returns(_reportRepo.Object);

        _timeProvider = new Mock<ITimeProvider>();
        _timeProvider.Setup(t => t.UtcNow).Returns(FixedUtcNow);

        _logger = new Mock<ILogger<ReconciliationJobHealthCheck>>();
        _sut = new ReconciliationJobHealthCheck(
            _unitOfWork.Object,
            _timeProvider.Object,
            _logger.Object);
    }

    private static ReconciliationReport CreateCompletedReportWithAge(double ageHours)
    {
        var start = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-10));
        var end = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1));
        var report = ReconciliationReport.Create(start, end, Guid.NewGuid());
        report.MarkInProgress();
        report.Complete(new ReconciliationStats(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0));

        var completedAt = new DateTimeOffset(FixedUtcNow.AddHours(-ageHours), TimeSpan.Zero);
        typeof(ReconciliationReport)
            .GetProperty(nameof(ReconciliationReport.CompletedAt))!
            .SetValue(report, (DateTimeOffset?)completedAt);
        return report;
    }

    private void SetupLatestReport(ReconciliationReport? report)
    {
        _reportRepo
            .Setup(r => r.GetLatestByStatusAsync(
                ReconciliationReportStatus.Completed,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(report);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(24)]
    [InlineData(47.9)]
    public async Task CheckHealthAsync_Should_ReturnHealthy_When_RecentCompletedReport(
        double ageHours)
    {
        // Arrange
        SetupLatestReport(CreateCompletedReportWithAge(ageHours));

        // Act
        var result = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        // Assert
        result.Status.Should().Be(HealthStatus.Healthy);
        result.Data["HasCompletedReport"].Should().Be(true);
    }

    [Fact]
    public async Task CheckHealthAsync_Should_ReturnDegraded_When_NoCompletedReport()
    {
        // Arrange
        SetupLatestReport(null);

        // Act
        var result = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        // Assert
        result.Status.Should().Be(HealthStatus.Degraded);
        result.Data["HasCompletedReport"].Should().Be(false);
    }

    [Theory]
    [InlineData(48)]
    [InlineData(72)]
    [InlineData(95.9)]
    public async Task CheckHealthAsync_Should_ReturnDegraded_When_CompletedReportIsStale(
        double ageHours)
    {
        // Arrange
        SetupLatestReport(CreateCompletedReportWithAge(ageHours));

        // Act
        var result = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        // Assert
        result.Status.Should().Be(HealthStatus.Degraded);
        result.Data["HasCompletedReport"].Should().Be(true);
    }

    [Theory]
    [InlineData(96)]
    [InlineData(200)]
    public async Task CheckHealthAsync_Should_ReturnUnhealthy_When_CompletedReportIsCriticallyStale(
        double ageHours)
    {
        // Arrange
        SetupLatestReport(CreateCompletedReportWithAge(ageHours));

        // Act
        var result = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        // Assert
        result.Status.Should().Be(HealthStatus.Unhealthy);
        result.Data["HasCompletedReport"].Should().Be(true);
    }

    [Fact]
    public async Task CheckHealthAsync_Should_ReturnUnhealthy_When_ExceptionIsThrown()
    {
        // Arrange
        _reportRepo
            .Setup(r => r.GetLatestByStatusAsync(
                ReconciliationReportStatus.Completed,
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Database error"));

        // Act
        var result = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        // Assert
        result.Status.Should().Be(HealthStatus.Unhealthy);
        result.Description.Should().Contain("Failed to check reconciliation job health");
        result.Exception.Should().BeOfType<InvalidOperationException>();
    }

    [Fact]
    public async Task CheckHealthAsync_Should_IncludeThresholdsInData()
    {
        // Arrange
        SetupLatestReport(null);

        // Act
        var result = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        // Assert
        result.Data.Should().ContainKey("DegradedThresholdHours")
            .WhoseValue.Should().Be(ReconciliationJobHealthCheck.DegradedThresholdHours);
        result.Data.Should().ContainKey("UnhealthyThresholdHours")
            .WhoseValue.Should().Be(ReconciliationJobHealthCheck.UnhealthyThresholdHours);
    }
}
