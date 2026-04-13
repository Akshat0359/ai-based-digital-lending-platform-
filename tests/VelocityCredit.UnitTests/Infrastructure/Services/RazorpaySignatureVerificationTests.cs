using System.Security.Cryptography;
using System.Text;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using VelocityCredit.Infrastructure.Options;
using VelocityCredit.Infrastructure.Services;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.Services;

[Trait("Category", "Unit")]
[Trait("Feature", "Razorpay")]
public class RazorpaySignatureVerificationTests
{
    private const string TestKeySecret = "test_key_secret_12345";
    private const string TestWebhookSecret = "whsec_test_webhook_secret";

    private readonly RazorpayService _sut;

    public RazorpaySignatureVerificationTests()
    {
        var httpClientFactory = new Mock<IHttpClientFactory>();
        httpClientFactory
            .Setup(f => f.CreateClient("Razorpay"))
            .Returns(new HttpClient());

        var options = Options.Create(new RazorpayOptions
        {
            KeyId = "rzp_test_key",
            KeySecret = TestKeySecret,
            WebhookSecret = TestWebhookSecret,
            BaseUrl = "https://api.razorpay.com/v1/"
        });

        var logger = new Mock<ILogger<RazorpayService>>();

        _sut = new RazorpayService(httpClientFactory.Object, options, logger.Object);
    }

    // ── Payment Signature ─────────────────────────────────────────────────────

    [Fact]
    public void VerifyPaymentSignature_ValidSignature_ReturnsTrue()
    {
        var orderId = "order_abc123";
        var paymentId = "pay_xyz456";
        var signature = ComputeHmac($"{orderId}|{paymentId}", TestKeySecret);

        var result = _sut.VerifyPaymentSignature(orderId, paymentId, signature);

        result.Should().BeTrue();
    }

    [Fact]
    public void VerifyPaymentSignature_InvalidSignature_ReturnsFalse()
    {
        var orderId = "order_abc123";
        var paymentId = "pay_xyz456";
        var invalidSignature = "deadbeefdeadbeefdeadbeefdeadbeef";

        var result = _sut.VerifyPaymentSignature(orderId, paymentId, invalidSignature);

        result.Should().BeFalse();
    }

    [Fact]
    public void VerifyPaymentSignature_TamperedOrderId_ReturnsFalse()
    {
        var orderId = "order_abc123";
        var paymentId = "pay_xyz456";
        var signature = ComputeHmac($"{orderId}|{paymentId}", TestKeySecret);

        // Use tampered order ID
        var result = _sut.VerifyPaymentSignature("order_tampered", paymentId, signature);

        result.Should().BeFalse();
    }

    [Fact]
    public void VerifyPaymentSignature_TamperedPaymentId_ReturnsFalse()
    {
        var orderId = "order_abc123";
        var paymentId = "pay_xyz456";
        var signature = ComputeHmac($"{orderId}|{paymentId}", TestKeySecret);

        var result = _sut.VerifyPaymentSignature(orderId, "pay_tampered", signature);

        result.Should().BeFalse();
    }

    // ── Webhook Signature ─────────────────────────────────────────────────────

    [Fact]
    public void VerifyWebhookSignature_ValidSignature_ReturnsTrue()
    {
        var rawBody = """{"event":"payment.captured","payload":{"id":"pay_123"}}""";
        var signature = ComputeHmac(rawBody, TestWebhookSecret);

        var result = _sut.VerifyWebhookSignature(rawBody, signature);

        result.Should().BeTrue();
    }

    [Fact]
    public void VerifyWebhookSignature_InvalidSignature_ReturnsFalse()
    {
        var rawBody = """{"event":"payment.captured","payload":{"id":"pay_123"}}""";
        var invalidSignature = "invalidsignature";

        var result = _sut.VerifyWebhookSignature(rawBody, invalidSignature);

        result.Should().BeFalse();
    }

    [Fact]
    public void VerifyWebhookSignature_TamperedBody_ReturnsFalse()
    {
        var rawBody = """{"event":"payment.captured","payload":{"id":"pay_123"}}""";
        var signature = ComputeHmac(rawBody, TestWebhookSecret);

        var tamperedBody = """{"event":"payment.captured","payload":{"id":"pay_TAMPERED"}}""";
        var result = _sut.VerifyWebhookSignature(tamperedBody, signature);

        result.Should().BeFalse();
    }

    // ── Helper ────────────────────────────────────────────────────────────────

    private static string ComputeHmac(string data, string secret)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(data));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
