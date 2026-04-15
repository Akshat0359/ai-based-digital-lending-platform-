using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using System.Diagnostics.Metrics;
using VelocityCredit.Infrastructure.Telemetry;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.Telemetry;

[Trait("Category", "Unit")]
[Trait("Feature", "Telemetry")]
public sealed class AdminMetricsTests : IDisposable
{
    private readonly ServiceProvider _sp;
    private readonly AdminMetrics _sut;

    public AdminMetricsTests()
    {
        var services = new ServiceCollection();
        services.AddMetrics();
        _sp = services.BuildServiceProvider();
        var meterFactory = _sp.GetRequiredService<IMeterFactory>();
        _sut = new AdminMetrics(meterFactory);
    }

    [Fact]
    public void MeterName_Should_BeVelocityCreditAdmin()
    {
        AdminMetrics.MeterName.Should().Be("VelocityCredit.Admin");
    }

    [Fact]
    public void RecordDashboardRequest_Should_NotThrow()
    {
        var act = () => _sut.RecordDashboardRequest(cached: true);
        act.Should().NotThrow();
    }

    [Fact]
    public void RecordDashboardRequest_Should_NotThrow_When_NotCached()
    {
        var act = () => _sut.RecordDashboardRequest(cached: false);
        act.Should().NotThrow();
    }

    [Fact]
    public void RecordDashboardRefreshDuration_Should_NotThrow()
    {
        var act = () => _sut.RecordDashboardRefreshDuration(150.5);
        act.Should().NotThrow();
    }

    [Fact]
    public void RecordReconciliationRun_Should_NotThrow()
    {
        var act = () => _sut.RecordReconciliationRun("completed");
        act.Should().NotThrow();
    }

    [Fact]
    public void RecordReconciliationDuration_Should_NotThrow()
    {
        var act = () => _sut.RecordReconciliationDuration(5200.0);
        act.Should().NotThrow();
    }

    [Fact]
    public void RecordReconciliationItems_Should_NotThrow()
    {
        var act = () => _sut.RecordReconciliationItems("matched", 42);
        act.Should().NotThrow();
    }

    [Fact]
    public void RecordAuditEntry_Should_NotThrow()
    {
        var act = () => _sut.RecordAuditEntry("user.disable", success: true);
        act.Should().NotThrow();
    }

    [Fact]
    public void RecordAuditEntry_Should_NotThrow_When_Failed()
    {
        var act = () => _sut.RecordAuditEntry("user.disable", success: false);
        act.Should().NotThrow();
    }

    [Fact]
    public void RecordBatchReviewSize_Should_NotThrow()
    {
        var act = () => _sut.RecordBatchReviewSize(25);
        act.Should().NotThrow();
    }

    [Fact]
    public void RecordBatchReviewDuration_Should_NotThrow()
    {
        var act = () => _sut.RecordBatchReviewDuration(320.0);
        act.Should().NotThrow();
    }

    [Fact]
    public void RecordDisbursementRetry_Should_NotThrow()
    {
        var act = () => _sut.RecordDisbursementRetry("success");
        act.Should().NotThrow();
    }

    [Fact]
    public void RecordNotificationRetry_Should_NotThrow()
    {
        var act = () => _sut.RecordNotificationRetry("failed");
        act.Should().NotThrow();
    }

    [Fact]
    public void RecordUserStatusToggle_Should_NotThrow()
    {
        var act = () => _sut.RecordUserStatusToggle("disable");
        act.Should().NotThrow();
    }

    [Fact]
    public void RecordExportGenerated_Should_NotThrow()
    {
        var act = () => _sut.RecordExportGenerated("csv");
        act.Should().NotThrow();
    }

    public void Dispose() => _sp.Dispose();
}
