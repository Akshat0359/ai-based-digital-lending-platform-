using System.Net;
using FluentAssertions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Moq.Protected;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Infrastructure.HealthChecks;
using VelocityCredit.Infrastructure.Options;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.HealthChecks;

[Trait("Category", "Unit")]
[Trait("Feature", "HealthChecks")]
public class RazorpayHealthCheckTests
{
    private readonly Mock<IHttpClientFactory> _httpClientFactory;
    private readonly Mock<ILogger<RazorpayHealthCheck>> _logger;
    private readonly Mock<HttpMessageHandler> _httpMessageHandler;
    private readonly Mock<IOptionsMonitor<RazorpayOptions>> _options;
    private readonly RazorpayOptions _optionsValue;
    private readonly RazorpayHealthCheck _sut;

    public RazorpayHealthCheckTests()
    {
        _httpMessageHandler = new Mock<HttpMessageHandler>();
        var httpClient = new HttpClient(_httpMessageHandler.Object)
        {
            BaseAddress = new Uri("https://api.razorpay.com/v1/")
        };

        _httpClientFactory = new Mock<IHttpClientFactory>();
        _httpClientFactory
            .Setup(f => f.CreateClient("Razorpay"))
            .Returns(httpClient);

        // The health check is now mode/key-prefix aware (Phase 04 §30.4).
        // Test default: Sandbox, valid test key — so the API ping path runs.
        _optionsValue = new RazorpayOptions
        {
            Mode = RazorpayMode.Sandbox,
            KeyId = "rzp_test_abc123",
            KeySecret = "secret",
            WebhookSecret = "wh_secret",
            HealthCheckCacheSeconds = 0, // disable caching so each test starts cold
        };
        _options = new Mock<IOptionsMonitor<RazorpayOptions>>();
        _options.Setup(o => o.CurrentValue).Returns(_optionsValue);

        _logger = new Mock<ILogger<RazorpayHealthCheck>>();
        _sut = new RazorpayHealthCheck(_httpClientFactory.Object, _options.Object, _logger.Object);
    }

    private void SetupHttpResponse(HttpStatusCode statusCode)
    {
        _httpMessageHandler
            .Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(new HttpResponseMessage(statusCode));
    }

    private void SetupHttpException(Exception exception)
    {
        _httpMessageHandler
            .Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .ThrowsAsync(exception);
    }

    [Fact]
    public async Task CheckHealthAsync_Should_ReturnHealthy_When_ApiReturns200()
    {
        // Arrange
        SetupHttpResponse(HttpStatusCode.OK);

        // Act
        var result = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        // Assert
        result.Status.Should().Be(HealthStatus.Healthy);
        result.Description.Should().Contain("reachable");
    }

    [Fact]
    public async Task CheckHealthAsync_Should_ReturnDegraded_When_ApiReturns401()
    {
        // Arrange
        SetupHttpResponse(HttpStatusCode.Unauthorized);

        // Act
        var result = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        // Assert
        result.Status.Should().Be(HealthStatus.Degraded);
        result.Description.Should().Contain("authentication failed");
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task CheckHealthAsync_Should_ReturnUnhealthy_When_ApiReturnsServerError(
        HttpStatusCode statusCode)
    {
        // Arrange
        SetupHttpResponse(statusCode);

        // Act
        var result = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        // Assert
        result.Status.Should().Be(HealthStatus.Unhealthy);
        result.Description.Should().Contain("status code");
    }

    [Fact]
    public async Task CheckHealthAsync_Should_ReturnUnhealthy_When_NetworkErrorOccurs()
    {
        // Arrange
        SetupHttpException(new HttpRequestException("Connection refused"));

        // Act
        var result = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        // Assert
        result.Status.Should().Be(HealthStatus.Unhealthy);
        result.Description.Should().Contain("unreachable");
        result.Exception.Should().BeOfType<HttpRequestException>();
    }

    [Fact]
    public async Task CheckHealthAsync_Should_ReturnUnhealthy_When_RequestTimesOut()
    {
        // Arrange — TaskCanceledException not triggered by the caller's token simulates a timeout
        SetupHttpException(new TaskCanceledException("The request timed out."));

        // Act
        var result = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        // Assert
        result.Status.Should().Be(HealthStatus.Unhealthy);
        result.Description.Should().Contain("timed out");
        result.Exception.Should().BeOfType<TaskCanceledException>();
    }

    // ── Phase 04 §30.4 — mode/key-prefix verification ─────────────────────

    [Fact]
    public async Task CheckHealthAsync_Should_ReturnUnhealthy_When_LiveMode_With_TestKey()
    {
        _optionsValue.Mode = RazorpayMode.Live;
        _optionsValue.KeyId = "rzp_test_abc"; // wrong prefix for Live

        var result = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        result.Status.Should().Be(HealthStatus.Unhealthy);
        result.Description.Should().Contain("Live");
        // Must NOT have called the API — the mismatch is detected pre-flight.
        _httpMessageHandler.Protected().Verify(
            "SendAsync", Times.Never(),
            ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>());
    }

    [Fact]
    public async Task CheckHealthAsync_Should_ReturnDegraded_When_SandboxMode_With_NonTestKey()
    {
        _optionsValue.Mode = RazorpayMode.Sandbox;
        _optionsValue.KeyId = "rzp_unrecognised_prefix";

        var result = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        result.Status.Should().Be(HealthStatus.Degraded);
    }

    [Fact]
    public async Task CheckHealthAsync_Should_ReturnHealthy_In_MockMode_Without_HttpCall()
    {
        _optionsValue.Mode = RazorpayMode.Mock;
        _optionsValue.KeyId = string.Empty;

        var result = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        result.Status.Should().Be(HealthStatus.Healthy);
        result.Description.Should().Contain("Mock");
        _httpMessageHandler.Protected().Verify(
            "SendAsync", Times.Never(),
            ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>());
    }

    [Fact]
    public async Task CheckHealthAsync_Should_Cache_Result_Across_Probes_When_Caching_Enabled()
    {
        _optionsValue.HealthCheckCacheSeconds = 60;
        SetupHttpResponse(HttpStatusCode.OK);

        var first = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);
        var second = await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        first.Status.Should().Be(HealthStatus.Healthy);
        second.Status.Should().Be(HealthStatus.Healthy);
        // Cache should suppress the second HTTP call.
        _httpMessageHandler.Protected().Verify(
            "SendAsync", Times.Once(),
            ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>());
    }

    [Fact]
    public async Task CheckHealthAsync_Should_Not_Cache_When_Disabled()
    {
        _optionsValue.HealthCheckCacheSeconds = 0; // disabled

        // Each call must return a fresh HttpResponseMessage (the prior one is
        // disposed by HttpClient). Using a factory ensures the second probe
        // doesn't get back a disposed instance.
        _httpMessageHandler
            .Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(() => new HttpResponseMessage(HttpStatusCode.OK));

        await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);
        await _sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        _httpMessageHandler.Protected().Verify(
            "SendAsync", Times.Exactly(2),
            ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>());
    }

    private sealed class TestTimeProvider : TimeProvider
    {
        private DateTimeOffset _now;
        public TestTimeProvider(DateTimeOffset start) => _now = start;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan delta) => _now = _now.Add(delta);
    }

    [Fact]
    public async Task CheckHealthAsync_Should_Refresh_Cache_After_Expiration_Window()
    {
        // Drive cache expiration via a fake clock so we deterministically
        // exercise the time-based eviction path on the internal test-seam ctor.
        _optionsValue.HealthCheckCacheSeconds = 30;
        var fakeTime = new TestTimeProvider(DateTimeOffset.UtcNow);

        _httpMessageHandler
            .Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(() => new HttpResponseMessage(HttpStatusCode.OK));

        var sut = new RazorpayHealthCheck(
            _httpClientFactory.Object, _options.Object, fakeTime, _logger.Object);

        // First probe → cold cache → HTTP call (#1).
        await sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);
        // Within window → served from cache.
        fakeTime.Advance(TimeSpan.FromSeconds(15));
        await sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);
        // Past window → cache expired → HTTP call (#2).
        fakeTime.Advance(TimeSpan.FromSeconds(20));
        await sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        _httpMessageHandler.Protected().Verify(
            "SendAsync", Times.Exactly(2),
            ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>());
    }

    [Fact]
    public async Task CheckHealthAsync_Should_Invalidate_Cache_When_Options_Fingerprint_Changes()
    {
        // Phase 04 §30.4 — when IOptionsMonitor surfaces a credential rotation
        // (Mode/KeyId/BaseUrl) the cached probe must be discarded, otherwise
        // readiness would keep reporting the previous result for up to
        // HealthCheckCacheSeconds. We mutate the options in-place between
        // probes (the mock returns _optionsValue.CurrentValue each time).
        _optionsValue.HealthCheckCacheSeconds = 60;
        var fakeTime = new TestTimeProvider(DateTimeOffset.UtcNow);

        _httpMessageHandler
            .Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(() => new HttpResponseMessage(HttpStatusCode.OK));

        var sut = new RazorpayHealthCheck(
            _httpClientFactory.Object, _options.Object, fakeTime, _logger.Object);

        // Probe #1 — cold cache → HTTP call.
        await sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        // Probe #2 — same fingerprint → served from cache (no HTTP call).
        await sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        // Rotate KeyId; well within the 60 s TTL window.
        _optionsValue.KeyId = "rzp_test_rotated";

        // Probe #3 — fingerprint changed → cache invalidated → HTTP call.
        await sut.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        _httpMessageHandler.Protected().Verify(
            "SendAsync", Times.Exactly(2),
            ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>());
    }
}