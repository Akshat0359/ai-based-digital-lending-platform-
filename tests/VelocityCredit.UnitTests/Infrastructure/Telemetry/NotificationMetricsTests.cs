using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using System.Diagnostics.Metrics;
using VelocityCredit.Infrastructure.Telemetry;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.Telemetry;

[Trait("Category", "Unit")]
[Trait("Feature", "Telemetry")]
public sealed class NotificationMetricsTests : IDisposable
{
    private readonly ServiceProvider _sp;
    private readonly NotificationMetrics _sut;

    public NotificationMetricsTests()
    {
        var services = new ServiceCollection();
        services.AddMetrics();
        _sp = services.BuildServiceProvider();
        var meterFactory = _sp.GetRequiredService<IMeterFactory>();
        _sut = new NotificationMetrics(meterFactory);
    }

    [Fact]
    public void MeterName_Should_BeVelocityCreditNotifications()
    {
        NotificationMetrics.MeterName.Should().Be("VelocityCredit.Notifications");
    }

    [Fact]
    public void RecordNotificationSent_Should_NotThrow_When_EmailChannel()
    {
        var act = () => _sut.RecordNotificationSent("email");
        act.Should().NotThrow();
    }

    [Fact]
    public void RecordNotificationSent_Should_NotThrow_When_SmsChannel()
    {
        var act = () => _sut.RecordNotificationSent("sms");
        act.Should().NotThrow();
    }

    [Fact]
    public void RecordNotificationFailed_Should_NotThrow_When_EmailChannel()
    {
        var act = () => _sut.RecordNotificationFailed("email");
        act.Should().NotThrow();
    }

    [Fact]
    public void RecordNotificationFailed_Should_NotThrow_When_PushChannel()
    {
        var act = () => _sut.RecordNotificationFailed("push");
        act.Should().NotThrow();
    }

    [Fact]
    public void UpdateQueueDepth_Should_NotThrow_When_PositiveDepth()
    {
        var act = () => _sut.UpdateQueueDepth(42);
        act.Should().NotThrow();
    }

    [Fact]
    public void UpdateQueueDepth_Should_NotThrow_When_ZeroDepth()
    {
        var act = () => _sut.UpdateQueueDepth(0);
        act.Should().NotThrow();
    }

    [Fact]
    public void UpdateQueueDepth_Should_AcceptMultipleUpdates()
    {
        var act = () =>
        {
            _sut.UpdateQueueDepth(10);
            _sut.UpdateQueueDepth(5);
            _sut.UpdateQueueDepth(0);
        };
        act.Should().NotThrow();
    }

    public void Dispose() => _sp.Dispose();
}
