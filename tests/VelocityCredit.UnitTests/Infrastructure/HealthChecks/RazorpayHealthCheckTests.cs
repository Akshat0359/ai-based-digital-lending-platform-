using System.Net;
using FluentAssertions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Moq;
using Moq.Protected;
using VelocityCredit.Infrastructure.HealthChecks;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.HealthChecks;

[Trait("Category", "Unit")]
[Trait("Feature", "HealthChecks")]
public class RazorpayHealthCheckTests
{
    private readonly Mock<IHttpClientFactory> _httpClientFactory;
    private readonly Mock<ILogger<RazorpayHealthCheck>> _logger;
    private readonly Mock<HttpMessageHandler> _httpMessageHandler;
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

        _logger = new Mock<ILogger<RazorpayHealthCheck>>();
        _sut = new RazorpayHealthCheck(_httpClientFactory.Object, _logger.Object);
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
}
