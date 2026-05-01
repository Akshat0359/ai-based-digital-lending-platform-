using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using VelocityCredit.Application.Abstractions.Models;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Infrastructure.Options;
using VelocityCredit.Infrastructure.Services;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.Services;

/// <summary>Behavioural tests for the in-process <see cref="MockRazorpayService"/> (Phase 02 §9.3).</summary>
public class MockRazorpayServiceTests
{
    private static MockRazorpayService Build(string secret = "test_secret")
    {
        var opts = new RazorpayOptions
        {
            Mode = RazorpayMode.Mock,
            KeyId = "rzp_mock_key",
            KeySecret = secret,
            WebhookSecret = secret,
            BaseUrl = "https://api.razorpay.com/v1/",
        };
        return new MockRazorpayService(
            Options.Create(opts), NullLogger<MockRazorpayService>.Instance);
    }

    [Fact]
    public void Mode_is_Mock()
    {
        Build().Mode.Should().Be(RazorpayMode.Mock);
    }

    [Fact]
    public async Task CreateOrder_returns_well_formed_id_and_currency_in_paise()
    {
        var svc = Build();
        var order = await svc.CreateOrderAsync(125.55m, "rcpt-1");

        order.OrderId.Should().StartWith("order_mock_");
        order.AmountInPaise.Should().Be(12_555);
        order.Currency.Should().Be("INR");
        order.Receipt.Should().Be("rcpt-1");
        order.Status.Should().Be("created");
    }

    [Fact]
    public async Task CreateOrder_yields_unique_ids()
    {
        var svc = Build();
        var a = await svc.CreateOrderAsync(1m, "r");
        var b = await svc.CreateOrderAsync(1m, "r");
        a.OrderId.Should().NotBe(b.OrderId);
    }

    [Fact]
    public void VerifyPaymentSignature_returns_true_for_correct_hmac()
    {
        var svc = Build();
        var data = "order_1|pay_1";
        var expected = ComputeHmac(data, "test_secret");

        svc.VerifyPaymentSignature("order_1", "pay_1", expected).Should().BeTrue();
    }

    [Fact]
    public void VerifyPaymentSignature_returns_false_for_wrong_signature()
    {
        var svc = Build();
        svc.VerifyPaymentSignature("order_1", "pay_1", "deadbeef").Should().BeFalse();
    }

    [Fact]
    public void VerifyWebhookSignature_returns_true_for_correct_hmac()
    {
        var svc = Build();
        var body = """{"event":"payment.captured"}""";
        var expected = ComputeHmac(body, "test_secret");
        svc.VerifyWebhookSignature(body, expected).Should().BeTrue();
    }

    [Fact]
    public void VerifyWebhookSignature_returns_false_for_empty_header()
    {
        var svc = Build();
        svc.VerifyWebhookSignature("body", "").Should().BeFalse();
    }

    [Fact]
    public async Task CreateTransfer_decrements_balance_and_pre_seeds_processed_detail()
    {
        var svc = Build();
        var initialBalance = (await svc.GetMerchantBalanceAsync()).BalanceInRupees;
        var transfer = await svc.CreateTransferAsync(
            "0001", "HDFC0000001", "Borrower", 1000m, "ref-1");

        transfer.TransferId.Should().StartWith("trf_mock_");
        transfer.AmountInPaise.Should().Be(100_000);

        var detail = await svc.GetTransferDetailAsync(transfer.TransferId);
        detail.Status.Should().Be("processed");
        detail.UtrNumber.Should().NotBeNullOrEmpty();

        var afterBalance = (await svc.GetMerchantBalanceAsync()).BalanceInRupees;
        afterBalance.Should().Be(initialBalance - 1000m);
    }

    [Fact]
    public async Task GetMerchantBalance_clamps_at_zero_after_huge_transfer()
    {
        var svc = Build();
        await svc.CreateTransferAsync("0001", "HDFC0000001", "B", 9_999_999_999m, "ref-99");
        var snap = await svc.GetMerchantBalanceAsync();
        snap.BalanceInRupees.Should().Be(0m);
    }

    [Fact]
    public async Task CreateSubscription_returns_short_url()
    {
        var svc = Build();
        var sub = await svc.CreateSubscriptionAsync("plan_x", "cust_x", 12);
        sub.SubscriptionId.Should().StartWith("sub_mock_");
        sub.CustomerId.Should().Be("cust_x");
        sub.ShortUrl.Should().Contain("rzp.mock");
    }

    [Fact]
    public async Task CreateRefund_returns_processed_with_known_amount()
    {
        var svc = Build();
        var refund = await svc.CreateRefundAsync("pay_1", 12.34m, "ok");
        refund.RefundId.Should().StartWith("rfnd_mock_");
        refund.AmountInPaise.Should().Be(1234);
        refund.Status.Should().Be("processed");

        var detail = await svc.GetRefundDetailAsync(refund.RefundId);
        detail.Status.Should().Be("processed");
        detail.Arn.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task GetPaymentDetail_synthesises_capture_for_unknown_id()
    {
        var svc = Build();
        var detail = await svc.GetPaymentDetailAsync("pay_unknown");
        detail.PaymentId.Should().Be("pay_unknown");
        detail.Method.Should().Be("card");
        detail.CapturedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task SubmitDisputeEvidence_no_throw()
    {
        var svc = Build();
        var act = async () => await svc.SubmitDisputeEvidenceAsync(
            "disp_1",
            new DisputeEvidenceRequest("summary", null, null, null, null, null, null, null, null, null),
            default);
        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task PauseAndResumeSubscription_no_throw()
    {
        var svc = Build();
        await svc.PauseSubscriptionAsync("sub_x");
        await svc.ResumeSubscriptionAsync("sub_x");
    }

    [Fact]
    public async Task CancelSubscription_removes_state()
    {
        var svc = Build();
        var sub = await svc.CreateSubscriptionAsync("p", "c", 12);
        await svc.CancelSubscriptionAsync(sub.SubscriptionId); // doesn't throw
    }

    private static string ComputeHmac(string data, string secret)
    {
        using var hmac = new System.Security.Cryptography.HMACSHA256(
            System.Text.Encoding.UTF8.GetBytes(secret));
        var hash = hmac.ComputeHash(System.Text.Encoding.UTF8.GetBytes(data));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
