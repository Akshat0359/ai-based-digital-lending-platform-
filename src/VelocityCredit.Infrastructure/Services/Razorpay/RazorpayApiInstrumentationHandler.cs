using System.Diagnostics;
using VelocityCredit.Infrastructure.Telemetry;

namespace VelocityCredit.Infrastructure.Services.Razorpay;

/// <summary>
/// HTTP delegating handler that records the Phase 02 §18.4 outbound API
/// signals (<c>razorpay.api.call_duration_ms</c>, <c>razorpay.api.errors</c>)
/// and the Phase 04 §30.2 <c>razorpay.api.{METHOD} {endpoint}</c> trace
/// spans for every request issued through the typed <c>"Razorpay"</c> HttpClient.
/// </summary>
public sealed class RazorpayApiInstrumentationHandler : DelegatingHandler
{
    private readonly RazorpayMetrics _metrics;

    public RazorpayApiInstrumentationHandler(RazorpayMetrics metrics)
    {
        _metrics = metrics;
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var start = Stopwatch.GetTimestamp();
        var endpoint = ClassifyEndpoint(request);
        var method = request.Method.Method;

        // Phase 04 §30.2 — distributed-trace span around the outbound call.
        // The standard HttpClient instrumentation already creates a span, but
        // this one carries Razorpay-specific tags (endpoint with :id collapsed,
        // mode-aware descriptor) that downstream dashboards filter on.
        using var span = RazorpayActivitySource.Source.StartActivity(
            RazorpayActivitySource.ApiCallSpan(method, endpoint),
            ActivityKind.Client);
        span?.SetTag("razorpay.endpoint", endpoint);
        span?.SetTag("razorpay.method", method);

        HttpResponseMessage? response = null;
        try
        {
            response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
            span?.SetTag("razorpay.status", (int)response.StatusCode);
            if (!response.IsSuccessStatusCode)
            {
                span?.SetStatus(ActivityStatusCode.Error, $"http-{(int)response.StatusCode}");
            }
            return response;
        }
        catch (Exception ex)
        {
            span?.SetStatus(ActivityStatusCode.Error, ex.GetType().Name);
            _metrics.ApiErrors.Add(
                1,
                new KeyValuePair<string, object?>("endpoint", endpoint),
                new KeyValuePair<string, object?>("method", method),
                new KeyValuePair<string, object?>("error_class", "transport"));
            throw;
        }
        finally
        {
            var elapsedMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            var status = response?.StatusCode is { } sc ? ((int)sc).ToString() : "0";
            _metrics.ApiCallDurationMs.Record(
                elapsedMs,
                new KeyValuePair<string, object?>("endpoint", endpoint),
                new KeyValuePair<string, object?>("method", method),
                new KeyValuePair<string, object?>("status", status));

            if (response is not null && !response.IsSuccessStatusCode)
            {
                _metrics.ApiErrors.Add(
                    1,
                    new KeyValuePair<string, object?>("endpoint", endpoint),
                    new KeyValuePair<string, object?>("method", method),
                    new KeyValuePair<string, object?>("status", status));
            }
        }
    }

    /// <summary>
    /// Reduces the request URL to a low-cardinality endpoint label suitable
    /// as a metric tag (e.g. <c>orders</c>, <c>payments/:id</c>,
    /// <c>subscriptions/:id/pause</c>). Razorpay IDs in path segments are
    /// collapsed to <c>:id</c>.
    /// </summary>
    private static string ClassifyEndpoint(HttpRequestMessage request)
    {
        if (request.RequestUri is null) return "unknown";
        var path = request.RequestUri.IsAbsoluteUri
            ? request.RequestUri.AbsolutePath
            : request.RequestUri.OriginalString;

        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var labels = new List<string>(segments.Length);
        foreach (var seg in segments)
        {
            // Skip the leading "v1" segment, if present.
            if (labels.Count == 0 && seg.Equals("v1", StringComparison.OrdinalIgnoreCase))
                continue;

            labels.Add(LooksLikeRazorpayId(seg) ? ":id" : seg);
        }
        return labels.Count == 0 ? "/" : string.Join('/', labels);
    }

    private static bool LooksLikeRazorpayId(string segment) =>
        segment.Length >= 8 && segment.Contains('_');
}
