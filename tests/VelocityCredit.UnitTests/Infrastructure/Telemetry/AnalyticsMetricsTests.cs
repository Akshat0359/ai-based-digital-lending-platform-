using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using System.Diagnostics.Metrics;
using VelocityCredit.Infrastructure.Telemetry;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.Telemetry;

[Trait("Category", "Unit")]
[Trait("Feature", "Telemetry")]
public sealed class AnalyticsMetricsTests : IDisposable
{
    private readonly ServiceProvider _sp;
    private readonly AnalyticsMetrics _sut;

    public AnalyticsMetricsTests()
    {
        var services = new ServiceCollection();
        services.AddMetrics();
        _sp = services.BuildServiceProvider();
        var meterFactory = _sp.GetRequiredService<IMeterFactory>();
        _sut = new AnalyticsMetrics(meterFactory);
    }

    [Fact]
    public void MeterName_Should_BeVelocityCreditAnalytics()
    {
        AnalyticsMetrics.MeterName.Should().Be("VelocityCredit.Analytics");
    }

    [Fact]
    public void RecordUpload_Should_NotThrow_When_PdfFileType()
    {
        var act = () => _sut.RecordUpload("pdf");
        act.Should().NotThrow();
    }

    [Fact]
    public void RecordUpload_Should_NotThrow_When_CsvFileType()
    {
        var act = () => _sut.RecordUpload("csv");
        act.Should().NotThrow();
    }

    [Fact]
    public void RecordParseDuration_Should_NotThrow()
    {
        var act = () => _sut.RecordParseDuration(150.3, "pdf");
        act.Should().NotThrow();
    }

    [Fact]
    public void RecordParseDuration_Should_NotThrow_When_ZeroDuration()
    {
        var act = () => _sut.RecordParseDuration(0, "csv");
        act.Should().NotThrow();
    }

    [Fact]
    public void RecordTransactionsParsed_Should_NotThrow_When_PositiveCount()
    {
        var act = () => _sut.RecordTransactionsParsed(100);
        act.Should().NotThrow();
    }

    [Fact]
    public void RecordTransactionsParsed_Should_NotThrow_When_ZeroCount()
    {
        var act = () => _sut.RecordTransactionsParsed(0);
        act.Should().NotThrow();
    }

    public void Dispose() => _sp.Dispose();
}
