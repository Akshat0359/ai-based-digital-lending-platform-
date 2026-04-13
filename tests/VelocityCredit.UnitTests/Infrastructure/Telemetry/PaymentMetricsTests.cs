using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using System.Diagnostics.Metrics;
using VelocityCredit.Infrastructure.Telemetry;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.Telemetry;

[Trait("Category", "Unit")]
[Trait("Feature", "Telemetry")]
public sealed class PaymentMetricsTests : IDisposable
{
    private readonly ServiceProvider _sp;
    private readonly PaymentMetrics _sut;

    public PaymentMetricsTests()
    {
        var services = new ServiceCollection();
        services.AddMetrics();
        _sp = services.BuildServiceProvider();
        var meterFactory = _sp.GetRequiredService<IMeterFactory>();
        _sut = new PaymentMetrics(meterFactory);
    }

    [Fact]
    public void MeterName_Should_BeVelocityCreditPayments()
    {
        PaymentMetrics.MeterName.Should().Be("VelocityCredit.Payments");
    }

    [Fact]
    public void RecordPaymentCreated_Should_NotThrow()
    {
        var act = () => _sut.RecordPaymentCreated();
        act.Should().NotThrow();
    }

    [Fact]
    public void RecordPaymentCreated_Should_NotThrow_When_CustomType()
    {
        var act = () => _sut.RecordPaymentCreated("upi");
        act.Should().NotThrow();
    }

    [Fact]
    public void RecordPaymentCaptured_Should_NotThrow()
    {
        var act = () => _sut.RecordPaymentCaptured();
        act.Should().NotThrow();
    }

    [Fact]
    public void RecordPaymentFailed_Should_NotThrow_When_ReasonIsNull()
    {
        var act = () => _sut.RecordPaymentFailed();
        act.Should().NotThrow();
    }

    [Fact]
    public void RecordPaymentFailed_Should_NotThrow_When_ReasonProvided()
    {
        var act = () => _sut.RecordPaymentFailed("insufficient_funds");
        act.Should().NotThrow();
    }

    [Fact]
    public void RecordPaymentRefunded_Should_NotThrow()
    {
        var act = () => _sut.RecordPaymentRefunded();
        act.Should().NotThrow();
    }

    [Fact]
    public void RecordWebhookProcessed_Should_NotThrow()
    {
        var act = () => _sut.RecordWebhookProcessed("payment.captured");
        act.Should().NotThrow();
    }

    [Fact]
    public void RecordWebhookDuration_Should_NotThrow()
    {
        var act = () => _sut.RecordWebhookDuration(42.5);
        act.Should().NotThrow();
    }

    [Fact]
    public void RecordDisbursementInitiated_Should_NotThrow()
    {
        var act = () => _sut.RecordDisbursementInitiated();
        act.Should().NotThrow();
    }

    [Fact]
    public void RecordDisbursementCompleted_Should_NotThrow()
    {
        var act = () => _sut.RecordDisbursementCompleted();
        act.Should().NotThrow();
    }

    public void Dispose() => _sp.Dispose();
}
