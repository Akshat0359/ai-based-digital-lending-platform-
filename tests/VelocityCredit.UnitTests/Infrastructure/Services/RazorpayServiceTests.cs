using System.Net;
using System.Security.Cryptography;
using System.Text;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using RichardSzalay.MockHttp;
using VelocityCredit.Infrastructure.Options;
using VelocityCredit.Infrastructure.Services;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.Services;

[Trait("Category", "Unit")]
[Trait("Feature", "Razorpay")]
public sealed class RazorpayServiceTests : IDisposable
{
    private const string TestKeySecret = "test_secret_key_for_hmac";
    private const string TestWebhookSecret = "whsec_test_webhook";
    private const string BaseUrl = "https://api.razorpay.com/v1/";

    private readonly MockHttpMessageHandler _mockHttp = new();
    private readonly RazorpayService _sut;

    public RazorpayServiceTests()
    {
        var httpClientFactory = new Mock<IHttpClientFactory>();
        httpClientFactory
            .Setup(f => f.CreateClient("Razorpay"))
            .Returns(() => _mockHttp.ToHttpClient().Also(c => c.BaseAddress = new Uri(BaseUrl)));

        var options = Options.Create(new RazorpayOptions
        {
            KeyId = "rzp_test_key",
            KeySecret = TestKeySecret,
            WebhookSecret = TestWebhookSecret,
            BaseUrl = BaseUrl
        });

        var logger = new Mock<ILogger<RazorpayService>>();
        _sut = new RazorpayService(httpClientFactory.Object, options, logger.Object);
    }

    // ── Amount Conversion (via CreateOrderAsync) ──────────────────────────────

    [Theory]
    [InlineData(100.50, 10050)]
    [InlineData(0, 0)]
    [InlineData(1, 100)]
    [InlineData(999.99, 99999)]
    public async Task CreateOrderAsync_Should_ConvertRupeesToPaise_When_AmountProvided(
        decimal rupees, long expectedPaise)
    {
        _mockHttp.When(HttpMethod.Post, $"{BaseUrl}orders")
            .Respond("application/json", $$"""
            {
                "id": "order_test123",
                "amount": {{expectedPaise}},
                "currency": "INR",
                "receipt": "rcpt_1",
                "status": "created"
            }
            """);

        var result = await _sut.CreateOrderAsync(rupees, "rcpt_1");

        result.AmountInPaise.Should().Be(expectedPaise);
        result.OrderId.Should().Be("order_test123");
        result.Status.Should().Be("created");
    }

    // ── CreateOrderAsync ──────────────────────────────────────────────────────

    [Fact]
    public async Task CreateOrderAsync_Should_ReturnOrderResult_When_ApiReturnsSuccess()
    {
        _mockHttp.When(HttpMethod.Post, $"{BaseUrl}orders")
            .Respond("application/json", """
            {
                "id": "order_ABC",
                "amount": 50000,
                "currency": "INR",
                "receipt": "receipt_42",
                "status": "created"
            }
            """);

        var result = await _sut.CreateOrderAsync(500m, "receipt_42");

        result.OrderId.Should().Be("order_ABC");
        result.AmountInPaise.Should().Be(50000);
        result.Currency.Should().Be("INR");
        result.Receipt.Should().Be("receipt_42");
        result.Status.Should().Be("created");
    }

    // ── Error Handling ────────────────────────────────────────────────────────

    [Fact]
    public async Task CreateOrderAsync_Should_ThrowRazorpayApiException_When_ApiReturnsError()
    {
        _mockHttp.When(HttpMethod.Post, $"{BaseUrl}orders")
            .Respond(HttpStatusCode.BadRequest, "application/json", """
            {
                "error": {
                    "code": "BAD_REQUEST_ERROR",
                    "description": "The amount must be at least INR 1.00.",
                    "field": "amount"
                }
            }
            """);

        var act = () => _sut.CreateOrderAsync(0.001m, "rcpt_err");

        var ex = await act.Should().ThrowAsync<RazorpayApiException>();
        ex.Which.Code.Should().Be("BAD_REQUEST_ERROR");
        ex.Which.Description.Should().Contain("amount must be at least");
        ex.Which.Field.Should().Be("amount");
    }

    [Fact]
    public async Task CreateOrderAsync_Should_ThrowHttpRequestException_When_NonJsonError()
    {
        _mockHttp.When(HttpMethod.Post, $"{BaseUrl}orders")
            .Respond(HttpStatusCode.InternalServerError, "text/plain", "Internal Server Error");

        var act = () => _sut.CreateOrderAsync(100m, "rcpt_500");

        await act.Should().ThrowAsync<HttpRequestException>();
    }

    // ── Signature Verification ────────────────────────────────────────────────

    [Fact]
    public void VerifyPaymentSignature_Should_ReturnTrue_When_SignatureValid()
    {
        var orderId = "order_test1";
        var paymentId = "pay_test1";
        var signature = ComputeHmac($"{orderId}|{paymentId}", TestKeySecret);

        _sut.VerifyPaymentSignature(orderId, paymentId, signature).Should().BeTrue();
    }

    [Fact]
    public void VerifyPaymentSignature_Should_ReturnFalse_When_SignatureInvalid()
    {
        _sut.VerifyPaymentSignature("order_1", "pay_1", "bad_sig").Should().BeFalse();
    }

    [Fact]
    public void VerifyWebhookSignature_Should_ReturnTrue_When_SignatureValid()
    {
        var body = """{"event":"payment.authorized"}""";
        var signature = ComputeHmac(body, TestWebhookSecret);

        _sut.VerifyWebhookSignature(body, signature).Should().BeTrue();
    }

    [Fact]
    public void VerifyWebhookSignature_Should_ReturnFalse_When_BodyTampered()
    {
        var body = """{"event":"payment.authorized"}""";
        var signature = ComputeHmac(body, TestWebhookSecret);

        _sut.VerifyWebhookSignature(body + "x", signature).Should().BeFalse();
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static string ComputeHmac(string data, string secret)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(data));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public void Dispose() => _mockHttp.Dispose();
}

internal static class HttpClientExtensions
{
    internal static HttpClient Also(this HttpClient client, Action<HttpClient> configure)
    {
        configure(client);
        return client;
    }
}
