using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using System.Diagnostics.Metrics;
using VelocityCredit.Infrastructure.Telemetry;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.Telemetry;

[Trait("Category", "Unit")]
[Trait("Feature", "Telemetry")]
[Trait("Component", "Telemetry")]
public sealed class AiMetricsTests : IDisposable
{
    private readonly ServiceProvider _sp;
    private readonly AiMetrics _sut;

    public AiMetricsTests()
    {
        var services = new ServiceCollection();
        services.AddMetrics();
        _sp = services.BuildServiceProvider();
        var meterFactory = _sp.GetRequiredService<IMeterFactory>();
        _sut = new AiMetrics(meterFactory);
    }

    [Fact]
    public void MeterName_Should_BeVelocityCreditAI()
    {
        AiMetrics.MeterName.Should().Be("VelocityCredit.AI");
    }

    [Fact]
    public void Constructor_Should_CreateSuccessfully_With_IMeterFactory()
    {
        // Assert — sut was created in the constructor without throwing
        _sut.Should().NotBeNull();
    }

    [Fact]
    public void RecordInference_Should_NotThrow()
    {
        var act = () => _sut.RecordInference("credit_scoring", 42.5);
        act.Should().NotThrow();
    }

    [Fact]
    public void RecordInferenceError_Should_NotThrow()
    {
        var act = () => _sut.RecordInferenceError("credit_scoring");
        act.Should().NotThrow();
    }

    [Fact]
    public void RecordChatMessage_Should_NotThrow()
    {
        var act = () => _sut.RecordChatMessage("inbound");
        act.Should().NotThrow();
    }

    [Fact]
    public void RecordToolInvocation_Should_NotThrow()
    {
        var act = () => _sut.RecordToolInvocation("get_balance");
        act.Should().NotThrow();
    }

    [Fact]
    public void RecordChatFallback_Should_NotThrow()
    {
        var act = () => _sut.RecordChatFallback();
        act.Should().NotThrow();
    }

    [Fact]
    public void RecordPiiDetection_Should_NotThrow()
    {
        var act = () => _sut.RecordPiiDetection("email");
        act.Should().NotThrow();
    }

    public void Dispose() => _sp.Dispose();
}
