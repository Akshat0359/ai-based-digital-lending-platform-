using System.Diagnostics.Metrics;

namespace VelocityCredit.Infrastructure.Telemetry;

/// <summary>
/// OpenTelemetry metrics instrumentation for AI/ML services.
/// Tracks inference execution, chatbot interactions, tool invocations, and PII detections.
/// </summary>
public sealed class AiMetrics
{
    public const string MeterName = "VelocityCredit.AI";

    private readonly Counter<long> _inferencesTotal;
    private readonly Counter<long> _inferenceErrorsTotal;
    private readonly Histogram<double> _inferenceDurationMs;
    private readonly Counter<long> _chatbotMessagesTotal;
    private readonly Counter<long> _chatbotToolInvocations;
    private readonly Counter<long> _chatbotFallbacksTotal;
    private readonly Counter<long> _piiDetectionsTotal;

    public AiMetrics(IMeterFactory meterFactory)
    {
        var meter = meterFactory.Create(MeterName);

        _inferencesTotal = meter.CreateCounter<long>(
            "velocity.ai.inferences_total",
            description: "Total inferences run");

        _inferenceErrorsTotal = meter.CreateCounter<long>(
            "velocity.ai.inference_errors_total",
            description: "Total inference errors");

        _inferenceDurationMs = meter.CreateHistogram<double>(
            "velocity.ai.inference_duration_ms",
            unit: "ms",
            description: "Inference time in milliseconds");

        _chatbotMessagesTotal = meter.CreateCounter<long>(
            "velocity.ai.chatbot_messages_total",
            description: "Total chatbot messages");

        _chatbotToolInvocations = meter.CreateCounter<long>(
            "velocity.ai.chatbot_tool_invocations",
            description: "Total tool invocations");

        _chatbotFallbacksTotal = meter.CreateCounter<long>(
            "velocity.ai.chatbot_fallbacks_total",
            description: "Total fallback responses");

        _piiDetectionsTotal = meter.CreateCounter<long>(
            "velocity.ai.pii_detections_total",
            description: "Total PII detections");
    }

    public void RecordInference(string modelName, double durationMs)
    {
        _inferencesTotal.Add(1, new KeyValuePair<string, object?>("model_name", modelName));
        _inferenceDurationMs.Record(durationMs, new KeyValuePair<string, object?>("model_name", modelName));
    }

    public void RecordInferenceError(string modelName)
        => _inferenceErrorsTotal.Add(1, new KeyValuePair<string, object?>("model_name", modelName));

    public void RecordChatMessage(string direction)
        => _chatbotMessagesTotal.Add(1, new KeyValuePair<string, object?>("direction", direction));

    public void RecordToolInvocation(string toolName)
        => _chatbotToolInvocations.Add(1, new KeyValuePair<string, object?>("tool_name", toolName));

    public void RecordChatFallback()
        => _chatbotFallbacksTotal.Add(1);

    public void RecordPiiDetection(string piiType)
        => _piiDetectionsTotal.Add(1, new KeyValuePair<string, object?>("pii_type", piiType));
}
