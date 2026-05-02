using System.Buffers;
using System.Text.Json;

namespace VelocityCredit.Infrastructure.Logging;

/// <summary>
/// Redaction helpers for Razorpay-sensitive data — implements the destructuring
/// policy described in
/// <c>docs/PhasePlans/RazorpayCompletion/04-CROSS_CUTTING_CONCERNS.md</c> §27.1:
/// <list type="bullet">
///   <item><description><c>KeySecret</c>, <c>WebhookSecret</c></description></item>
///   <item><description><c>Authorization</c> headers</description></item>
///   <item><description>Razorpay payload properties named
///     <c>card</c>, <c>vpa</c>, <c>bank_account</c></description></item>
/// </list>
/// <para>
/// Used at logging sites that emit raw Razorpay request/response bodies, raw
/// webhook bodies, or HTTP headers. Logging frameworks across the codebase
/// (Microsoft.Extensions.Logging + OpenTelemetry) do not have a standard
/// "destructure-by-name" hook the way Serilog does, so the redaction is
/// applied explicitly at the call site by feeding the raw string through
/// <see cref="RedactJson"/> or <see cref="RedactHeader"/>.
/// </para>
/// </summary>
public static class RazorpayLogRedactor
{
    /// <summary>Single placeholder used in place of any redacted value.</summary>
    public const string Placeholder = "***REDACTED***";

    /// <summary>Property names whose values must never appear in logs (case-insensitive).</summary>
    public static readonly IReadOnlySet<string> SensitiveJsonPropertyNames =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            // Razorpay options secrets — surfaced when the bound options DTO
            // is accidentally serialised to a log line.
            "KeySecret",
            "WebhookSecret",
            "key_secret",
            "webhook_secret",

            // Razorpay payload properties carrying borrower PII / payment-instrument
            // data. These appear under payload.payment.entity in Razorpay envelopes
            // for `payment.captured` / `payment.authorized`.
            "card",
            "vpa",
            "bank_account",

            // Header-style nested objects ("Authorization") that may appear when
            // raw HttpRequestMessage headers are logged.
            "Authorization",
            "authorization",
        };

    /// <summary>HTTP header names whose values must never appear in logs (case-insensitive).</summary>
    public static readonly IReadOnlySet<string> SensitiveHeaderNames =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Authorization",
            // The webhook signature is not a secret per se, but logging it makes
            // replay-style abuse against the audit log trivial; treat it as
            // sensitive by default.
            "X-Razorpay-Signature",
            "Cookie",
            "Set-Cookie",
        };

    /// <summary>
    /// Returns <paramref name="rawJson"/> with any property whose name is in
    /// <see cref="SensitiveJsonPropertyNames"/> replaced by
    /// <see cref="Placeholder"/>. The redaction walks the JSON tree, so
    /// nested occurrences (e.g. <c>payload.payment.entity.card.last4</c>)
    /// are scrubbed regardless of depth.
    /// </summary>
    /// <param name="rawJson">A string that *may* be JSON. Non-JSON inputs are passed through the substring scrubber.</param>
    /// <returns>Redacted JSON string, or the substring-scrubbed value when <paramref name="rawJson"/> is not JSON.</returns>
    public static string RedactJson(string? rawJson)
    {
        if (string.IsNullOrEmpty(rawJson))
            return rawJson ?? string.Empty;

        try
        {
            using var doc = JsonDocument.Parse(rawJson);
            var buffer = new ArrayBufferWriter<byte>(rawJson.Length);
            using (var writer = new Utf8JsonWriter(buffer))
            {
                WriteRedacted(doc.RootElement, writer);
            }
            return System.Text.Encoding.UTF8.GetString(buffer.WrittenSpan);
        }
        catch (JsonException)
        {
            // Not JSON — caller passed a plain string, header value, etc.
            // Fall back to the substring redactor so we still scrub well-known
            // patterns ("KeySecret=…", "Authorization: Basic …") that may
            // appear in concatenated log lines.
            return RedactSubstring(rawJson);
        }
    }

    /// <summary>
    /// Returns a redacted representation of an HTTP header value. Header names
    /// that match <see cref="SensitiveHeaderNames"/> always return
    /// <see cref="Placeholder"/>; other headers are returned verbatim.
    /// </summary>
    public static string RedactHeader(string headerName, string? headerValue)
    {
        if (string.IsNullOrEmpty(headerName))
            return headerValue ?? string.Empty;
        return SensitiveHeaderNames.Contains(headerName)
            ? Placeholder
            : (headerValue ?? string.Empty);
    }

    /// <summary>
    /// Returns <c>true</c> when <paramref name="propertyName"/> matches a known
    /// sensitive key (case-insensitive). Exposed for callers that build
    /// structured log scopes manually.
    /// </summary>
    public static bool IsSensitiveProperty(string? propertyName) =>
        !string.IsNullOrEmpty(propertyName)
        && SensitiveJsonPropertyNames.Contains(propertyName);

    private static void WriteRedacted(JsonElement element, Utf8JsonWriter writer)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (var prop in element.EnumerateObject())
                {
                    writer.WritePropertyName(prop.Name);
                    if (IsSensitiveProperty(prop.Name))
                    {
                        writer.WriteStringValue(Placeholder);
                    }
                    else
                    {
                        WriteRedacted(prop.Value, writer);
                    }
                }
                writer.WriteEndObject();
                break;

            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (var item in element.EnumerateArray())
                    WriteRedacted(item, writer);
                writer.WriteEndArray();
                break;

            case JsonValueKind.String:
                writer.WriteStringValue(element.GetString());
                break;

            case JsonValueKind.Number:
            case JsonValueKind.True:
            case JsonValueKind.False:
            case JsonValueKind.Null:
            default:
                writer.WriteRawValue(element.GetRawText());
                break;
        }
    }

    /// <summary>
    /// Best-effort scrubber for free-form strings that contain key=value or
    /// header-style payloads. Replaces the value side of any
    /// <c>"SensitiveName":"…"</c>, <c>SensitiveName=…</c> or
    /// <c>SensitiveName: …</c> match with <see cref="Placeholder"/>.
    /// </summary>
    internal static string RedactSubstring(string raw)
    {
        if (string.IsNullOrEmpty(raw))
            return raw;

        var output = raw;
        foreach (var name in SensitiveJsonPropertyNames)
        {
            var escaped = System.Text.RegularExpressions.Regex.Escape(name);

            // "name":"value"  → "name":"REDACTED"
            output = System.Text.RegularExpressions.Regex.Replace(
                output,
                "\"" + escaped + "\"\\s*:\\s*\"[^\"]*\"",
                "\"" + name + "\":\"" + Placeholder + "\"",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);

            // name=value (until whitespace, semicolon or comma)
            output = System.Text.RegularExpressions.Regex.Replace(
                output,
                "\\b" + escaped + "\\s*=\\s*[^\\s;,]+",
                name + "=" + Placeholder,
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);

            // name: value (header form, not preceded by `"` to avoid double-redaction)
            output = System.Text.RegularExpressions.Regex.Replace(
                output,
                "(?<![\"])\\b" + escaped + "\\b\\s*:\\s*[^\\r\\n,]+",
                name + ": " + Placeholder,
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        }
        return output;
    }
}
