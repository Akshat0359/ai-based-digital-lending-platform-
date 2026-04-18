using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VelocityCredit.Infrastructure.AI.Chatbot;
using VelocityCredit.Infrastructure.AI.Security;
using VelocityCredit.Infrastructure.Options;

namespace VelocityCredit.Infrastructure.HealthChecks;

/// <summary>
/// End-to-end AI readiness probe exposed under <c>/health/ai</c>.
/// Reports the three signals listed in
/// <c>docs/readiness/06_AI_AND_CONFIGURATION.md §2.1</c>:
/// <list type="bullet">
///   <item>Each ONNX file exists + SHA-256 matches the registry.</item>
///   <item><c>AI:OpenAI:ApiKey</c> is configured (<see cref="HealthStatus.Degraded"/> when missing —
///     the chatbot still works in FAQ fallback mode).</item>
///   <item>Semantic Kernel can build a chat-completion kernel.</item>
/// </list>
/// The overall result aggregates to the *worst* individual status:
/// Unhealthy &gt; Degraded &gt; Healthy.
/// </summary>
public sealed class AiReadinessHealthCheck : IHealthCheck
{
    private readonly ModelIntegrityCache _modelIntegrityCache;
    private readonly AiOptions _aiOptions;
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<AiReadinessHealthCheck> _logger;

    public AiReadinessHealthCheck(
        ModelIntegrityCache modelIntegrityCache,
        IOptions<AiOptions> aiOptions,
        IServiceProvider serviceProvider,
        ILogger<AiReadinessHealthCheck> logger)
    {
        _modelIntegrityCache = modelIntegrityCache;
        _aiOptions = aiOptions.Value;
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        var data = new Dictionary<string, object>();
        var reasons = new List<string>();

        var modelsStatus = CheckOnnxModels(data, reasons);
        var openAiStatus = CheckOpenAiKey(data, reasons);
        var kernelStatus = CheckSemanticKernel(data, reasons);

        data["reasons"] = reasons;

        var overall = Worst(modelsStatus, Worst(openAiStatus, kernelStatus));

        var description = overall switch
        {
            HealthStatus.Healthy => "All AI subsystems are ready.",
            HealthStatus.Degraded =>
                $"AI is running with reduced functionality: {string.Join("; ", reasons)}.",
            _ => $"AI is unavailable: {string.Join("; ", reasons)}."
        };

        return Task.FromResult(new HealthCheckResult(overall, description, data: data));
    }

    private HealthStatus CheckOnnxModels(
        IDictionary<string, object> data,
        ICollection<string> reasons)
    {
        // Uses the memoised cache so repeated /health/ai or /health probes
        // don't rehash every ONNX file on every request — see ModelIntegrityCache.
        var result = _modelIntegrityCache.GetOrVerify();
        if (result.IsValid)
        {
            data["onnxModels"] = "Verified";
            data["onnxModelsPath"] = _aiOptions.ModelsPath;
            return HealthStatus.Healthy;
        }

        var ex = result.Error;
        if (ex is not null)
            _logger.LogWarning(ex, "AI readiness: ONNX model verification failed");
        data["onnxModels"] = "Missing or tampered";
        if (ex is not null)
            data["onnxModelsError"] = ex.Message;
        reasons.Add(
            "ONNX model files are missing or their SHA-256 does not match the registry " +
            "(credit-score / health / recommendation / anomaly endpoints will return errors)");
        // Degraded, not Unhealthy, so non-AI endpoints remain "ready to serve".
        return HealthStatus.Degraded;
    }

    private HealthStatus CheckOpenAiKey(
        IDictionary<string, object> data,
        ICollection<string> reasons)
    {
        var sharedKey = _aiOptions.OpenAI.ApiKey;
        var chatbotKey = _aiOptions.Chatbot.ApiKey;
        var hasKey = !string.IsNullOrWhiteSpace(sharedKey)
                     || !string.IsNullOrWhiteSpace(chatbotKey);
        var usingOllama =
            _aiOptions.Chatbot.Provider.Equals("Ollama", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(_aiOptions.Chatbot.OllamaEndpoint);

        if (hasKey)
        {
            data["openAiApiKey"] = "Configured";
            return HealthStatus.Healthy;
        }

        if (usingOllama)
        {
            data["openAiApiKey"] = "Not configured (Ollama provider in use)";
            return HealthStatus.Healthy;
        }

        data["openAiApiKey"] = "Not configured";
        reasons.Add(
            "AI:OpenAI:ApiKey is not configured — chatbot runs in FAQ-only fallback " +
            "and transaction categorisation uses the keyword engine");
        // Degraded — not Unhealthy — per the doc's §2.1 table.
        return HealthStatus.Degraded;
    }

    private HealthStatus CheckSemanticKernel(
        IDictionary<string, object> data,
        ICollection<string> reasons)
    {
        // Resolve from a root scope so we can participate in whatever lifetime
        // ChatbotKernelFactory was registered under (it is Scoped).
        using var scope = _serviceProvider.CreateScope();
        var factory = scope.ServiceProvider.GetService<ChatbotKernelFactory>();

        if (factory is null)
        {
            data["semanticKernel"] = "Not registered";
            reasons.Add("ChatbotKernelFactory is not registered in DI");
            return HealthStatus.Unhealthy;
        }

        if (!factory.IsChatCompletionConfigured)
        {
            // No provider at all — but kernel still builds in FAQ-only mode.
            // We report Degraded so /health/ai stays yellow.
            try
            {
                _ = factory.CreateKernel();
                data["semanticKernel"] = "FAQ-only (no provider configured)";
                data["chatbotMode"] = "FaqFallback";
                reasons.Add(
                    "Semantic Kernel is running in FAQ-only mode because no chat-completion " +
                    "provider is configured");
                return HealthStatus.Degraded;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "AI readiness: Semantic Kernel build failed");
                data["semanticKernel"] = "Build failed";
                data["semanticKernelError"] = ex.Message;
                reasons.Add("Semantic Kernel failed to build: " + ex.Message);
                return HealthStatus.Unhealthy;
            }
        }

        try
        {
            _ = factory.CreateKernel();
            data["semanticKernel"] = $"Ready ({_aiOptions.Chatbot.Provider})";
            data["chatbotMode"] =
                _aiOptions.Chatbot.Provider.Equals("Ollama", StringComparison.OrdinalIgnoreCase)
                    ? "Ollama" : "OpenAI";
            return HealthStatus.Healthy;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "AI readiness: Semantic Kernel build failed");
            data["semanticKernel"] = "Build failed";
            data["semanticKernelError"] = ex.Message;
            reasons.Add("Semantic Kernel failed to build: " + ex.Message);
            return HealthStatus.Unhealthy;
        }
    }

    private static HealthStatus Worst(HealthStatus a, HealthStatus b)
    {
        // Lower enum value = worse status (Unhealthy=0, Degraded=1, Healthy=2).
        return (int)a < (int)b ? a : b;
    }
}
