namespace VelocityCredit.Contracts.AI;

/// <summary>
/// Non-sensitive snapshot of the AI subsystem's configuration, served by
/// <c>GET /api/v1/ai/status</c> so the Blazor UI can render friendly
/// degradation banners. See <c>docs/readiness/06_AI_AND_CONFIGURATION.md §2.2</c>.
/// </summary>
public sealed record AiStatusDto
{
    /// <summary>
    /// True when every ONNX model listed in <c>model_registry.json</c> is
    /// present on disk with a matching SHA-256. When false, the UI should
    /// hide "Generate Score" / recommendation actions.
    /// </summary>
    public bool OnnxModelsReady { get; init; }

    /// <summary>
    /// How the chatbot will answer right now:
    /// <list type="bullet">
    ///   <item><c>OpenAI</c> — a cloud API key is configured.</item>
    ///   <item><c>Ollama</c> — a local Ollama endpoint is configured.</item>
    ///   <item><c>FaqFallback</c> — no LLM configured; chatbot answers from the hard-coded FAQ plugin.</item>
    /// </list>
    /// </summary>
    public string ChatbotMode { get; init; } = "FaqFallback";
}
