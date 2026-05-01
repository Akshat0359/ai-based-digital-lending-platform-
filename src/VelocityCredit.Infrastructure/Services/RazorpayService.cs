using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Models;
using VelocityCredit.Domain.Common;
using VelocityCredit.Infrastructure.Options;

namespace VelocityCredit.Infrastructure.Services;

public class RazorpayService : IRazorpayService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly RazorpayOptions _options;
    private readonly ILogger<RazorpayService> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public RazorpayService(
        IHttpClientFactory httpClientFactory,
        IOptions<RazorpayOptions> options,
        ILogger<RazorpayService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _options = options.Value;
        _logger = logger;
    }

    public string KeyId => _options.KeyId ?? string.Empty;

    public string DefaultSubscriptionPlanId => _options.DefaultSubscriptionPlanId ?? string.Empty;

    public Domain.Enums.RazorpayMode Mode => _options.Mode;

    public async Task<RazorpayOrderResult> CreateOrderAsync(
        decimal amountInRupees, string receipt, string currency = "INR",
        Dictionary<string, string>? notes = null, CancellationToken ct = default)
    {
        var amountInPaise = RupeesToPaise(amountInRupees);
        var payload = new { amount = amountInPaise, currency, receipt, notes };

        using var client = CreateClient();
        var response = await client.PostAsJsonAsync("orders", payload, JsonOptions, ct);
        await EnsureSuccessAsync(response, ct);

        using var doc = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        var root = doc.RootElement;

        return new RazorpayOrderResult(
            OrderId: root.GetProperty("id").GetString()!,
            AmountInPaise: root.GetProperty("amount").GetInt64(),
            Currency: root.GetProperty("currency").GetString()!,
            Receipt: root.GetProperty("receipt").GetString()!,
            Status: root.GetProperty("status").GetString()!);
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
        var expected = ComputeHmacSha256(rawBody, _options.WebhookSecret);
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expected),
            Encoding.UTF8.GetBytes(signatureHeader));
    }

    public async Task<RazorpayPaymentDetail> GetPaymentDetailAsync(
        string razorpayPaymentId, CancellationToken ct = default)
    {
        using var client = CreateClient();
        var response = await client.GetAsync($"payments/{razorpayPaymentId}", ct);
        await EnsureSuccessAsync(response, ct);

        using var doc = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        var root = doc.RootElement;

        return new RazorpayPaymentDetail(
            PaymentId: root.GetProperty("id").GetString()!,
            Method: root.TryGetProperty("method", out var m) ? m.GetString() : null,
            Bank: root.TryGetProperty("bank", out var b) ? b.GetString() : null,
            Vpa: root.TryGetProperty("vpa", out var v) ? v.GetString() : null,
            CardNetwork: root.TryGetProperty("card", out var c)
                && c.TryGetProperty("network", out var n) ? n.GetString() : null,
            Fee: root.TryGetProperty("fee", out var f) ? f.GetInt64() : null,
            Tax: root.TryGetProperty("tax", out var t) ? t.GetInt64() : null,
            CapturedAt: root.TryGetProperty("captured_at", out var ca)
                && ca.ValueKind == JsonValueKind.Number
                ? DateTimeOffset.FromUnixTimeSeconds(ca.GetInt64()).UtcDateTime : null);
    }

    public async Task<RazorpayTransferResult> CreateTransferAsync(
        string accountNumber, string ifscCode, string beneficiaryName,
        decimal amountInRupees, string referenceId, CancellationToken ct = default)
    {
        var amountInPaise = RupeesToPaise(amountInRupees);
        var payload = new
        {
            account_number = accountNumber,
            ifsc = ifscCode,
            name = beneficiaryName,
            amount = amountInPaise,
            currency = "INR",
            reference_id = referenceId
        };

        using var client = CreateClient();
        var response = await client.PostAsJsonAsync("transfers", payload, JsonOptions, ct);
        await EnsureSuccessAsync(response, ct);

        using var doc = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        var root = doc.RootElement;

        return new RazorpayTransferResult(
            TransferId: root.GetProperty("id").GetString()!,
            Status: root.GetProperty("status").GetString()!,
            AmountInPaise: root.GetProperty("amount").GetInt64());
    }

    public async Task<RazorpayTransferDetail> GetTransferDetailAsync(
        string transferId, CancellationToken ct = default)
    {
        using var client = CreateClient();
        var response = await client.GetAsync($"transfers/{transferId}", ct);
        await EnsureSuccessAsync(response, ct);

        using var doc = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        var root = doc.RootElement;

        return new RazorpayTransferDetail(
            TransferId: root.GetProperty("id").GetString()!,
            Status: root.GetProperty("status").GetString()!,
            UtrNumber: root.TryGetProperty("utr", out var u) ? u.GetString() : null,
            CompletedAt: root.TryGetProperty("processed_at", out var p)
                && p.ValueKind == JsonValueKind.Number
                ? DateTimeOffset.FromUnixTimeSeconds(p.GetInt64()).UtcDateTime : null,
            FailureReason: root.TryGetProperty("failure_reason", out var fr)
                ? fr.GetString() : null);
    }

    public async Task<RazorpaySubscriptionResult> CreateSubscriptionAsync(
        string planId, string customerId, int totalCount,
        CancellationToken ct = default)
    {
        var payload = new
        {
            plan_id = planId,
            customer_id = customerId,
            total_count = totalCount,
            quantity = 1
        };

        using var client = CreateClient();
        var response = await client.PostAsJsonAsync("subscriptions", payload, JsonOptions, ct);
        await EnsureSuccessAsync(response, ct);

        using var doc = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        var root = doc.RootElement;

        return new RazorpaySubscriptionResult(
            SubscriptionId: root.GetProperty("id").GetString()!,
            CustomerId: root.GetProperty("customer_id").GetString()!,
            Status: root.GetProperty("status").GetString()!,
            ShortUrl: root.TryGetProperty("short_url", out var s) ? s.GetString() : null);
    }

    public async Task<string> CreateCustomerAsync(
        string name, string email, string phone, CancellationToken ct = default)
    {
        var payload = new { name, email, contact = phone };

        using var client = CreateClient();
        var response = await client.PostAsJsonAsync("customers", payload, JsonOptions, ct);
        await EnsureSuccessAsync(response, ct);

        using var doc = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        return doc.RootElement.GetProperty("id").GetString()!;
    }

    public async Task CancelSubscriptionAsync(
        string subscriptionId, CancellationToken ct = default)
    {
        using var client = CreateClient();
        var payload = new { cancel_at_cycle_end = 0 };
        var response = await client.PostAsJsonAsync(
            $"subscriptions/{subscriptionId}/cancel", payload, JsonOptions, ct);
        await EnsureSuccessAsync(response, ct);
    }

    public async Task<RazorpaySubscriptionResult> GetSubscriptionAsync(
        string subscriptionId, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(subscriptionId);

        using var client = CreateClient();
        var response = await client.GetAsync($"subscriptions/{subscriptionId}", ct);
        await EnsureSuccessAsync(response, ct);

        using var doc = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        var root = doc.RootElement;

        return new RazorpaySubscriptionResult(
            SubscriptionId: root.GetProperty("id").GetString()!,
            CustomerId: root.TryGetProperty("customer_id", out var c) ? (c.GetString() ?? string.Empty) : string.Empty,
            Status: root.TryGetProperty("status", out var s) ? (s.GetString() ?? string.Empty) : string.Empty,
            ShortUrl: root.TryGetProperty("short_url", out var u) ? u.GetString() : null);
    }

    public async Task<RazorpayRefundResult> CreateRefundAsync(
        string razorpayPaymentId, decimal? amountInRupees, string reason,
        CancellationToken ct = default)
    {
        var payload = new Dictionary<string, object> { ["notes"] = new { reason } };
        if (amountInRupees.HasValue)
            payload["amount"] = RupeesToPaise(amountInRupees.Value);

        using var client = CreateClient();
        var response = await client.PostAsJsonAsync(
            $"payments/{razorpayPaymentId}/refund", payload, JsonOptions, ct);
        await EnsureSuccessAsync(response, ct);

        using var doc = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        var root = doc.RootElement;

        return new RazorpayRefundResult(
            RefundId: root.GetProperty("id").GetString()!,
            AmountInPaise: root.GetProperty("amount").GetInt64(),
            Status: root.GetProperty("status").GetString()!);
    }

    public async Task<RazorpayRefundDetail> GetRefundDetailAsync(
        string razorpayRefundId, CancellationToken ct = default)
    {
        using var client = CreateClient();
        var response = await client.GetAsync($"refunds/{razorpayRefundId}", ct);
        await EnsureSuccessAsync(response, ct);

        using var doc = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        var root = doc.RootElement;

        return new RazorpayRefundDetail(
            RefundId: root.GetProperty("id").GetString()!,
            PaymentId: root.GetProperty("payment_id").GetString()!,
            AmountInPaise: root.GetProperty("amount").GetInt64(),
            Status: root.GetProperty("status").GetString()!,
            Arn: root.TryGetProperty("acquirer_data", out var ad)
                && ad.ValueKind == JsonValueKind.Object
                && ad.TryGetProperty("arn", out var arnEl) ? arnEl.GetString() : null,
            FailureReason: root.TryGetProperty("notes", out var notes)
                && notes.ValueKind == JsonValueKind.Object
                && notes.TryGetProperty("failure_reason", out var fr) ? fr.GetString() : null,
            ProcessedAt: root.TryGetProperty("processed_at", out var pa)
                && pa.ValueKind == JsonValueKind.Number
                && pa.TryGetInt64(out var paUnix)
                ? DateTimeOffset.FromUnixTimeSeconds(paUnix).UtcDateTime : null);
    }

    public async Task<RazorpayBalanceSnapshot> GetMerchantBalanceAsync(CancellationToken ct = default)
    {
        using var client = CreateClient();
        var response = await client.GetAsync("balance", ct);
        await EnsureSuccessAsync(response, ct);

        using var doc = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        var root = doc.RootElement;

        var balancePaise = root.GetProperty("balance").GetInt64();
        var currency = root.TryGetProperty("currency", out var cur) ? cur.GetString() ?? "INR" : "INR";

        return new RazorpayBalanceSnapshot(
            BalanceInRupees: balancePaise / 100m,
            Currency: currency,
            FetchedAt: DateTime.UtcNow);
    }

    public async Task PauseSubscriptionAsync(string subscriptionId, CancellationToken ct = default)
    {
        using var client = CreateClient();
        var payload = new { pause_at = "now" };
        var response = await client.PostAsJsonAsync(
            $"subscriptions/{subscriptionId}/pause", payload, JsonOptions, ct);
        await EnsureSuccessAsync(response, ct);
    }

    public async Task ResumeSubscriptionAsync(string subscriptionId, CancellationToken ct = default)
    {
        using var client = CreateClient();
        var payload = new { resume_at = "now" };
        var response = await client.PostAsJsonAsync(
            $"subscriptions/{subscriptionId}/resume", payload, JsonOptions, ct);
        await EnsureSuccessAsync(response, ct);
    }

    public async Task SubmitDisputeEvidenceAsync(
        string razorpayDisputeId,
        DisputeEvidenceRequest request,
        CancellationToken ct = default)
    {
        // Razorpay's contest API expects a flat document map. Only include
        // fields the caller populated — null fields are dropped by JsonOptions.
        var payload = new Dictionary<string, object?>
        {
            ["summary"] = request.Summary,
            ["shipping_proof"] = request.ShippingProofUrl,
            ["billing_proof"] = request.BillingProofUrl,
            ["cancellation_proof"] = request.CancellationProofUrl,
            ["customer_communication"] = request.CustomerCommunication,
            ["proof_of_service"] = request.ProofOfServiceUrl,
            ["explanation_letter"] = request.ExplanationLetter,
            ["refund_confirmation"] = request.RefundConfirmation,
            ["access_activity_log"] = request.AccessActivityLog,
            ["other_evidence"] = request.OtherEvidence,
        };
        if (request.OtherDocumentIds is { Count: > 0 } docs)
            payload["other_documents"] = docs;

        using var client = CreateClient();
        using var content = JsonContent.Create(payload, options: JsonOptions);
        using var message = new HttpRequestMessage(HttpMethod.Put,
            $"disputes/{razorpayDisputeId}/contest")
        {
            Content = content
        };
        var response = await client.SendAsync(message, ct);
        await EnsureSuccessAsync(response, ct);
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private HttpClient CreateClient() => _httpClientFactory.CreateClient("Razorpay");

    private static long RupeesToPaise(decimal amountInRupees)
    {
        var rounded = MoneyConstants.Round(amountInRupees);
        return checked((long)(rounded * 100m));
    }

    private static string ComputeHmacSha256(string data, string secret)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(data));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static async Task EnsureSuccessAsync(
        HttpResponseMessage response, CancellationToken ct)
    {
        if (response.IsSuccessStatusCode) return;

        var body = await response.Content.ReadAsStringAsync(ct);
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("error", out var error))
            {
                throw new RazorpayApiException(
                    error.TryGetProperty("code", out var c)
                        ? c.GetString() ?? "UNKNOWN" : "UNKNOWN",
                    error.TryGetProperty("description", out var d)
                        ? d.GetString() ?? body : body,
                    error.TryGetProperty("field", out var f) ? f.GetString() : null);
            }
        }
        catch (JsonException) { /* Not a JSON error body — fall through */ }

        response.EnsureSuccessStatusCode();
    }
}
