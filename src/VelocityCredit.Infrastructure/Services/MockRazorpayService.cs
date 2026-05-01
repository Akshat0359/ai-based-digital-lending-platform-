using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Models;
using VelocityCredit.Domain.Common;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Infrastructure.Options;

namespace VelocityCredit.Infrastructure.Services;

/// <summary>
/// In-process implementation of <see cref="IRazorpayService"/> selected when
/// <c>RazorpayOptions.Mode</c> is <see cref="RazorpayMode.Mock"/>. No network
/// calls — every operation is satisfied from thread-safe in-memory state.
/// Phase 02 §9.3.
/// </summary>
/// <remarks>
/// <para>
/// The mock is deliberately permissive: it accepts any well-formed input and
/// always succeeds. Tests that need failure modes should instead inject their
/// own <see cref="IRazorpayService"/> double (Moq, NSubstitute). The mock's
/// purpose is to let local development and CI exercise the full payment flow
/// (order → checkout → webhook) without depending on Razorpay's test plane.
/// </para>
/// <para>
/// Webhook signature verification uses HMAC-SHA256 against
/// <c>RazorpayOptions.WebhookSecret</c>, exactly matching production semantics.
/// Payment-signature verification follows the same algorithm Razorpay docs.
/// </para>
/// </remarks>
public sealed class MockRazorpayService : IRazorpayService
{
    private readonly RazorpayOptions _options;
    private readonly ILogger<MockRazorpayService> _logger;

    private readonly ConcurrentDictionary<string, RazorpayOrderResult> _orders = new();
    private readonly ConcurrentDictionary<string, RazorpayPaymentDetail> _payments = new();
    private readonly ConcurrentDictionary<string, RazorpayTransferDetail> _transfers = new();
    private readonly ConcurrentDictionary<string, RazorpaySubscriptionResult> _subscriptions = new();
    private readonly ConcurrentDictionary<string, RazorpayRefundDetail> _refunds = new();
    private readonly ConcurrentDictionary<string, string> _customers = new();
    private decimal _merchantBalance = 1_000_000m; // ₹10 lakh seed balance

    private long _seq;

    public MockRazorpayService(
        IOptions<RazorpayOptions> options,
        ILogger<MockRazorpayService> logger)
    {
        _options = options.Value;
        _logger = logger;
        if (_options.Mode != RazorpayMode.Mock)
        {
            // Defensive: DI wires the live RazorpayService when Mode != Mock,
            // but log if the operator constructed this directly anyway.
            _logger.LogWarning(
                "MockRazorpayService is being used while Razorpay:Mode={Mode}. " +
                "Set Razorpay:Mode=Mock or wire RazorpayService instead.", _options.Mode);
        }
    }

    public RazorpayMode Mode => RazorpayMode.Mock;
    public string KeyId => string.IsNullOrEmpty(_options.KeyId) ? "rzp_mock_key" : _options.KeyId;
    public string DefaultSubscriptionPlanId =>
        string.IsNullOrEmpty(_options.DefaultSubscriptionPlanId) ? "plan_mock" : _options.DefaultSubscriptionPlanId;

    private string NextId(string prefix)
        => $"{prefix}_mock_{Interlocked.Increment(ref _seq):D10}";

    public Task<RazorpayOrderResult> CreateOrderAsync(
        decimal amountInRupees, string receipt, string currency = "INR",
        Dictionary<string, string>? notes = null, CancellationToken ct = default)
    {
        var id = NextId("order");
        var order = new RazorpayOrderResult(
            OrderId: id,
            AmountInPaise: RupeesToPaise(amountInRupees),
            Currency: currency,
            Receipt: receipt,
            Status: "created");
        _orders[id] = order;
        _logger.LogDebug("Mock Razorpay order created: {OrderId}", id);
        return Task.FromResult(order);
    }

    public bool VerifyPaymentSignature(string orderId, string paymentId, string signature)
    {
        var data = $"{orderId}|{paymentId}";
        var expected = ComputeHmacSha256(data, _options.KeySecret);
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expected),
            Encoding.UTF8.GetBytes(signature));
    }

    public bool VerifyWebhookSignature(string rawBody, string signatureHeader)
    {
        if (string.IsNullOrEmpty(signatureHeader)) return false;
        var expected = ComputeHmacSha256(rawBody, _options.WebhookSecret);
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expected),
            Encoding.UTF8.GetBytes(signatureHeader));
    }

    public Task<RazorpayPaymentDetail> GetPaymentDetailAsync(
        string razorpayPaymentId, CancellationToken ct = default)
    {
        if (_payments.TryGetValue(razorpayPaymentId, out var existing))
            return Task.FromResult(existing);

        // Synthesise a default capture so test flows that haven't pre-seeded
        // the mock still get a consistent response.
        var detail = new RazorpayPaymentDetail(
            PaymentId: razorpayPaymentId,
            Method: "card",
            Bank: null,
            Vpa: null,
            CardNetwork: "Visa",
            Fee: 100,
            Tax: 18,
            CapturedAt: DateTime.UtcNow);
        _payments[razorpayPaymentId] = detail;
        return Task.FromResult(detail);
    }

    public Task<RazorpayTransferResult> CreateTransferAsync(
        string accountNumber, string ifscCode, string beneficiaryName,
        decimal amountInRupees, string referenceId, CancellationToken ct = default)
    {
        var id = NextId("trf");
        var amountInPaise = RupeesToPaise(amountInRupees);
        var result = new RazorpayTransferResult(id, "queued", amountInPaise);

        // Pre-seed a "processed" detail row that GetTransferDetailAsync will
        // return on the next poll, so the polling job converges.
        _transfers[id] = new RazorpayTransferDetail(
            TransferId: id,
            Status: "processed",
            UtrNumber: $"UTR{DateTime.UtcNow:yyyyMMddHHmmssfff}",
            CompletedAt: DateTime.UtcNow,
            FailureReason: null);

        _merchantBalance = Math.Max(0, _merchantBalance - amountInRupees);
        _logger.LogDebug(
            "Mock Razorpay transfer {TransferId} created for {Amount}, ref {Ref}",
            id, amountInRupees, referenceId);
        return Task.FromResult(result);
    }

    public Task<RazorpayTransferDetail> GetTransferDetailAsync(
        string transferId, CancellationToken ct = default)
    {
        if (_transfers.TryGetValue(transferId, out var existing))
            return Task.FromResult(existing);

        var detail = new RazorpayTransferDetail(
            TransferId: transferId,
            Status: "processed",
            UtrNumber: $"UTR{DateTime.UtcNow:yyyyMMddHHmmssfff}",
            CompletedAt: DateTime.UtcNow,
            FailureReason: null);
        _transfers[transferId] = detail;
        return Task.FromResult(detail);
    }

    public Task<RazorpaySubscriptionResult> CreateSubscriptionAsync(
        string planId, string customerId, int totalCount, CancellationToken ct = default)
    {
        var id = NextId("sub");
        var result = new RazorpaySubscriptionResult(
            SubscriptionId: id,
            CustomerId: customerId,
            Status: "created",
            ShortUrl: $"https://rzp.mock/sub/{id}");
        _subscriptions[id] = result;
        return Task.FromResult(result);
    }

    public Task<string> CreateCustomerAsync(
        string name, string email, string phone, CancellationToken ct = default)
    {
        var id = NextId("cust");
        _customers[id] = name;
        return Task.FromResult(id);
    }

    public Task CancelSubscriptionAsync(string subscriptionId, CancellationToken ct = default)
    {
        _subscriptions.TryRemove(subscriptionId, out _);
        return Task.CompletedTask;
    }

    public Task<RazorpaySubscriptionResult> GetSubscriptionAsync(
        string subscriptionId, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(subscriptionId);

        if (_subscriptions.TryGetValue(subscriptionId, out var existing))
            return Task.FromResult(existing);

        // Synthesise a stable response so flows that recover after an in-process
        // restart (e.g. integration tests that exercise resume-setup before
        // creating the subscription in the same process) still see a usable
        // hosted URL.
        var fabricated = new RazorpaySubscriptionResult(
            SubscriptionId: subscriptionId,
            CustomerId: string.Empty,
            Status: "created",
            ShortUrl: $"https://rzp.mock/sub/{subscriptionId}");
        return Task.FromResult(fabricated);
    }

    public Task PauseSubscriptionAsync(string subscriptionId, CancellationToken ct = default)
    {
        _logger.LogDebug("Mock pause subscription {SubscriptionId}", subscriptionId);
        return Task.CompletedTask;
    }

    public Task ResumeSubscriptionAsync(string subscriptionId, CancellationToken ct = default)
    {
        _logger.LogDebug("Mock resume subscription {SubscriptionId}", subscriptionId);
        return Task.CompletedTask;
    }

    public Task<RazorpayRefundResult> CreateRefundAsync(
        string razorpayPaymentId, decimal? amountInRupees, string reason,
        CancellationToken ct = default)
    {
        var id = NextId("rfnd");
        // Razorpay refunds default to the full payment amount when null is
        // supplied. We cannot know that here, so we round-trip the supplied
        // value and synthesise 0 for "full refund placeholder".
        var amountInPaise = amountInRupees.HasValue ? RupeesToPaise(amountInRupees.Value) : 0L;

        var detail = new RazorpayRefundDetail(
            RefundId: id,
            PaymentId: razorpayPaymentId,
            AmountInPaise: amountInPaise,
            Status: "processed",
            Arn: $"ARN{DateTime.UtcNow:yyyyMMddHHmmssfff}",
            FailureReason: null,
            ProcessedAt: DateTime.UtcNow);
        _refunds[id] = detail;

        return Task.FromResult(new RazorpayRefundResult(id, amountInPaise, "processed"));
    }

    public Task<RazorpayRefundDetail> GetRefundDetailAsync(
        string razorpayRefundId, CancellationToken ct = default)
    {
        if (_refunds.TryGetValue(razorpayRefundId, out var existing))
            return Task.FromResult(existing);
        var fallback = new RazorpayRefundDetail(
            RefundId: razorpayRefundId,
            PaymentId: "pay_mock_unknown",
            AmountInPaise: 0,
            Status: "processed",
            Arn: null,
            FailureReason: null,
            ProcessedAt: DateTime.UtcNow);
        return Task.FromResult(fallback);
    }

    public Task<RazorpayBalanceSnapshot> GetMerchantBalanceAsync(CancellationToken ct = default) =>
        Task.FromResult(new RazorpayBalanceSnapshot(_merchantBalance, "INR", DateTime.UtcNow));

    public Task SubmitDisputeEvidenceAsync(
        string razorpayDisputeId, DisputeEvidenceRequest request, CancellationToken ct = default)
    {
        _logger.LogDebug(
            "Mock dispute evidence submitted for {DisputeId} (summary={Summary})",
            razorpayDisputeId, request.Summary ?? "—");
        return Task.CompletedTask;
    }

    // ── Test-only seeding ────────────────────────────────────────────────────

    /// <summary>Test hook: seed a known payment detail so it surfaces from <see cref="GetPaymentDetailAsync"/>.</summary>
    internal void SeedPayment(RazorpayPaymentDetail detail) => _payments[detail.PaymentId] = detail;

    /// <summary>Test hook: seed the merchant balance returned by <see cref="GetMerchantBalanceAsync"/>.</summary>
    internal void SeedMerchantBalance(decimal balance) => _merchantBalance = balance;

    // ── Helpers ──────────────────────────────────────────────────────────────

    private static long RupeesToPaise(decimal amountInRupees)
    {
        var rounded = MoneyConstants.Round(amountInRupees);
        return checked((long)(rounded * 100m));
    }

    private static string ComputeHmacSha256(string data, string secret)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret ?? string.Empty));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(data));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
