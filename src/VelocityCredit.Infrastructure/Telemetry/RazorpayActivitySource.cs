using System.Diagnostics;

namespace VelocityCredit.Infrastructure.Telemetry;

/// <summary>
/// Phase 04 §30.2 — single
/// <see cref="ActivitySource"/> for the Razorpay integration. Spans started
/// here are exported through the OpenTelemetry tracer registered in
/// <c>VelocityCredit.ServiceDefaults/Extensions.cs</c> via
/// <c>AddSource(<see cref="SourceName"/>)</c>.
/// </summary>
/// <remarks>
/// <para>Span naming convention (matches §30.2):</para>
/// <list type="bullet">
///   <item><description><c>razorpay.webhook.dispatch</c> — outermost span around <c>WebhookDispatcher.DispatchAsync</c></description></item>
///   <item><description><c>razorpay.webhook.persist</c> — DB upsert (<c>WebhookEvents</c>) inside the dispatch span</description></item>
///   <item><description><c>razorpay.webhook.handle.{event_type}</c> — per-handler invocation span</description></item>
///   <item><description><c>razorpay.api.{METHOD} {endpoint}</c> — outbound HTTP call from <c>RazorpayApiInstrumentationHandler</c></description></item>
/// </list>
/// </remarks>
public static class RazorpayActivitySource
{
    /// <summary>
    /// Single OpenTelemetry source name for all Razorpay-tagged spans. Add
    /// this to the OpenTelemetry trace builder via <c>.AddSource(...)</c>.
    /// </summary>
    public const string SourceName = "VelocityCredit.Razorpay";

    /// <summary>
    /// Globally-shared <see cref="ActivitySource"/>. Cheap to import — the
    /// underlying <see cref="ActivitySource"/> only allocates spans when at
    /// least one listener is registered.
    /// </summary>
    public static readonly ActivitySource Source = new(SourceName);

    /// <summary>Span name for the outermost dispatcher activity.</summary>
    public const string WebhookDispatchSpan = "razorpay.webhook.dispatch";

    /// <summary>Span name for the inner audit-row INSERT.</summary>
    public const string WebhookPersistSpan = "razorpay.webhook.persist";

    /// <summary>
    /// Builds the per-handler span name. <paramref name="eventType"/> is the
    /// raw Razorpay event type (e.g. <c>payment.captured</c>); the resulting
    /// span name embeds it directly so the OTel collector can pivot on it.
    /// </summary>
    public static string WebhookHandleSpan(string eventType) =>
        $"razorpay.webhook.handle.{eventType}";

    /// <summary>Builds the outbound API call span name.</summary>
    public static string ApiCallSpan(string method, string endpoint) =>
        $"razorpay.api.{method} {endpoint}";
}
