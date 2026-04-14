using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.SemanticKernel;
using VelocityCredit.Infrastructure.AI.Chatbot.Plugins;
using VelocityCredit.Infrastructure.Options;

namespace VelocityCredit.Infrastructure.AI.Chatbot;

/// <summary>
/// Factory that creates and configures a Semantic Kernel instance
/// with chat completion and function-calling plugins.
/// </summary>
public sealed class ChatbotKernelFactory
{
    private readonly ChatbotOptions _options;
    private readonly ILogger<ChatbotKernelFactory> _logger;

    public ChatbotKernelFactory(
        IOptions<AiOptions> aiOptions,
        ILogger<ChatbotKernelFactory> logger)
    {
        _options = aiOptions.Value.Chatbot;
        _logger = logger;
    }

    /// <summary>
    /// Returns true when chat completion is properly configured (Ollama endpoint or OpenAI key).
    /// </summary>
    public bool IsChatCompletionConfigured =>
        (_options.Provider.Equals("Ollama", StringComparison.OrdinalIgnoreCase)
         && !string.IsNullOrEmpty(_options.OllamaEndpoint))
        || !string.IsNullOrEmpty(_options.ApiKey);

    /// <summary>
    /// Creates a configured Semantic Kernel instance with plugins registered.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// Thrown when chat completion is not configured. Check <see cref="IsChatCompletionConfigured"/> first.
    /// </exception>
    public Kernel CreateKernel()
    {
        var builder = Kernel.CreateBuilder();
        ConfigureChatCompletion(builder);
        var kernel = builder.Build();

        // Register plugins
        kernel.Plugins.AddFromObject(new EmiCalculatorPlugin(), "EmiCalculator");
        kernel.Plugins.AddFromObject(new FaqPlugin(), "FAQ");

        _logger.LogDebug("Semantic Kernel created with provider {Provider}", _options.Provider);
        return kernel;
    }

    private void ConfigureChatCompletion(IKernelBuilder builder)
    {
        if (_options.Provider.Equals("Ollama", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrEmpty(_options.OllamaEndpoint))
        {
            // Ollama exposes an OpenAI-compatible API
            builder.AddOpenAIChatCompletion(
                modelId: _options.OllamaModel ?? "llama3.1:8b",
                apiKey: "ollama", // Placeholder for Ollama
                endpoint: new Uri(_options.OllamaEndpoint + "/v1"));

            _logger.LogInformation(
                "Chatbot configured for Ollama at {Endpoint}", _options.OllamaEndpoint);
            return;
        }

        var apiKey = _options.ApiKey;
        if (string.IsNullOrEmpty(apiKey))
        {
            _logger.LogWarning(
                "OpenAI API key not configured. Chatbot will use FAQ fallback responses.");
            return;
        }

        builder.AddOpenAIChatCompletion(
            modelId: _options.ModelId,
            apiKey: apiKey);

        _logger.LogInformation("Chatbot configured for OpenAI model {ModelId}", _options.ModelId);
    }
}
