using System.Net;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Infrastructure.Options;

namespace VelocityCredit.Infrastructure.HealthChecks;

/// <summary>
/// Phase 04 §30.4 health check that verifies connectivity to the Razorpay API
/// and that the deployed configuration is internally consistent.
/// <list type="bullet">
///   <item><description>
///   Verifies <see cref="RazorpayMode"/> matches the
///   <c>KeyId</c> prefix (a misconfigured pod fails its readiness probe
///   before any traffic reaches it).
///   </description></item>
///   <item><description>
///   Pings the cheapest authenticated GET endpoint
///   (<c>/v1/payments?count=1</c>).
///   </description></item>
///   <item><description>
///   Caches the result for
///   <see cref="RazorpayOptions.HealthCheckCacheSeconds"/> (default 30 s) to
///   avoid hammering Razorpay on every probe.
///   </description></item>
/// </list>
/// <para>
/// In <see cref="RazorpayMode.Mock"/> the API ping is skipped — the check is
/// a pure mode/config consistency assertion suitable for offline tests.
/// </para>
/// </summary>
public sealed class RazorpayHealthCheck : IHealthCheck
{
    private const string LiveKeyPrefix = "rzp_live_";
    private const string TestKeyPrefix = "rzp_test_";

    private readonly HttpClient _httpClient;
    private readonly IOptionsMonitor<RazorpayOptions> _options;
    private readonly TimeProvider _time;
    private readonly ILogger<RazorpayHealthCheck> _logger;

    private readonly object _cacheGate = new();
    private CachedResult? _cached;

    /// <summary>Constructor used by the DI container.</summary>
    public RazorpayHealthCheck(
        IHttpClientFactory httpClientFactory,
        IOptionsMonitor<RazorpayOptions> options,
        ILogger<RazorpayHealthCheck> logger)
        : this(httpClientFactory, options, TimeProvider.System, logger)
    {
    }

    /// <summary>Constructor exposed for tests so they can supply a fake clock.</summary>
    internal RazorpayHealthCheck(
        IHttpClientFactory httpClientFactory,
        IOptionsMonitor<RazorpayOptions> options,
        TimeProvider time,
        ILogger<RazorpayHealthCheck> logger)
    {
        ArgumentNullException.ThrowIfNull(httpClientFactory);
        _httpClient = httpClientFactory.CreateClient("Razorpay");
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _time = time ?? throw new ArgumentNullException(nameof(time));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        var options = _options.CurrentValue;

        // 1. Cache hit — avoid hammering the Razorpay API on every probe.
        if (TryReadCache(options, out var cachedResult))
            return cachedResult;

        // 2. Mode/key-prefix consistency check (free, runs every time we miss the cache).
        if (TryDetectModeMismatch(options, out var mismatch))
        {
            _logger.LogError(
                "Razorpay health check failed: Mode={Mode} but KeyId prefix is inconsistent",
                options.Mode);
            // Cache the failure with a short TTL so we don't re-emit the same
            // log line on every probe but still recover quickly after a fix.
            return WriteCache(options, mismatch);
        }

        // 3. Mock mode — no upstream to ping; report Healthy without HTTP I/O.
        if (options.Mode == RazorpayMode.Mock)
        {
            return WriteCache(options, HealthCheckResult.Healthy(
                "Razorpay health check passed (Mock mode — no upstream call)."));
        }

        // 4. Authenticated GET against the cheapest endpoint.
        try
        {
            using var response = await _httpClient.GetAsync(
                "payments?count=1", cancellationToken);

            HealthCheckResult result;
            if (response.IsSuccessStatusCode)
            {
                result = HealthCheckResult.Healthy(
                    $"Razorpay API is reachable (mode={options.Mode}).");
            }
            else if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                result = HealthCheckResult.Degraded(
                    "Razorpay API is reachable but authentication failed. Check credentials.");
            }
            else
            {
                result = HealthCheckResult.Unhealthy(
                    $"Razorpay API returned status code {(int)response.StatusCode}.");
            }
            return WriteCache(options, result);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Razorpay API health check failed: network error");
            return WriteCache(options, HealthCheckResult.Unhealthy(
                "Razorpay API is unreachable.", ex));
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "Razorpay API health check timed out");
            return WriteCache(options, HealthCheckResult.Unhealthy(
                "Razorpay API health check timed out.", ex));
        }
    }

    /// <summary>
    /// Returns <c>true</c> when the bound <see cref="RazorpayOptions"/> declares
    /// a mode that is incompatible with the configured <c>KeyId</c> prefix.
    /// </summary>
    internal static bool TryDetectModeMismatch(RazorpayOptions options, out HealthCheckResult mismatch)
    {
        var keyId = options.KeyId ?? string.Empty;
        switch (options.Mode)
        {
            case RazorpayMode.Live:
                if (string.IsNullOrWhiteSpace(keyId))
                {
                    mismatch = HealthCheckResult.Unhealthy(
                        "Razorpay:Mode is 'Live' but Razorpay:KeyId is empty.");
                    return true;
                }
                if (!keyId.StartsWith(LiveKeyPrefix, StringComparison.Ordinal))
                {
                    mismatch = HealthCheckResult.Unhealthy(
                        $"Razorpay:Mode is 'Live' but Razorpay:KeyId does not start with '{LiveKeyPrefix}'.");
                    return true;
                }
                break;

            case RazorpayMode.Sandbox:
                if (!string.IsNullOrWhiteSpace(keyId)
                    && keyId.StartsWith(LiveKeyPrefix, StringComparison.Ordinal))
                {
                    mismatch = HealthCheckResult.Unhealthy(
                        $"Razorpay:Mode is 'Sandbox' but Razorpay:KeyId starts with '{LiveKeyPrefix}'.");
                    return true;
                }
                if (!string.IsNullOrWhiteSpace(keyId)
                    && !keyId.StartsWith(TestKeyPrefix, StringComparison.Ordinal))
                {
                    // Not a hard fail (some test merchants use rzp_*); mark Degraded.
                    mismatch = HealthCheckResult.Degraded(
                        $"Razorpay:Mode is 'Sandbox' but Razorpay:KeyId does not start with '{TestKeyPrefix}'.");
                    return true;
                }
                break;

            case RazorpayMode.Mock:
                // No prefix rule for Mock.
                break;
        }
        mismatch = default!;
        return false;
    }

    private bool TryReadCache(RazorpayOptions options, out HealthCheckResult result)
    {
        if (options.HealthCheckCacheSeconds <= 0)
        {
            result = default;
            return false;
        }
        var fingerprint = ComputeOptionsFingerprint(options);
        lock (_cacheGate)
        {
            // Phase 04 §30.4 — also gate on a fingerprint of the live options
            // (Mode + KeyId + BaseUrl). When IOptionsMonitor surfaces a credential
            // rotation or a Live↔Test switch the cached probe must be discarded
            // immediately, otherwise readiness can keep reporting the previous
            // result for up to HealthCheckCacheSeconds and either delay recovery
            // after rotation or mask a freshly-introduced misconfiguration.
            if (_cached is { } c
                && c.OptionsFingerprint == fingerprint
                && _time.GetUtcNow() - c.At < TimeSpan.FromSeconds(options.HealthCheckCacheSeconds))
            {
                result = c.Result;
                return true;
            }
        }
        result = default;
        return false;
    }

    private HealthCheckResult WriteCache(RazorpayOptions options, HealthCheckResult result)
    {
        if (options.HealthCheckCacheSeconds <= 0)
            return result;
        var fingerprint = ComputeOptionsFingerprint(options);
        lock (_cacheGate)
        {
            _cached = new CachedResult(result, _time.GetUtcNow(), fingerprint);
        }
        return result;
    }

    private static string ComputeOptionsFingerprint(RazorpayOptions options)
        => string.Concat(
            options.Mode.ToString(), '|',
            options.KeyId ?? string.Empty, '|',
            options.BaseUrl ?? string.Empty);

    private sealed record CachedResult(
        HealthCheckResult Result,
        DateTimeOffset At,
        string OptionsFingerprint);
}
