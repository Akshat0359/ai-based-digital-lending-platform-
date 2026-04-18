using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.SemanticKernel;
using VelocityCredit.Application.Abstractions;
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
    private readonly OpenAiOptions _openAiOptions;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILoggerFactory _loggerFactory;
    private readonly ILogger<ChatbotKernelFactory> _logger;

    public ChatbotKernelFactory(
        IOptions<AiOptions> aiOptions,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILoggerFactory loggerFactory)
    {
        _options = aiOptions.Value.Chatbot;
        _openAiOptions = aiOptions.Value.OpenAI;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _loggerFactory = loggerFactory;
        _logger = loggerFactory.CreateLogger<ChatbotKernelFactory>();
    }

    /// <summary>
    /// Resolves the OpenAI API key in this order:
    /// 1. Chatbot-specific key (<c>AI:Chatbot:ApiKey</c>, legacy), then
    /// 2. Shared key (<c>AI:OpenAI:ApiKey</c>).
    /// </summary>
    private string? ResolvedApiKey =>
        !string.IsNullOrEmpty(_options.ApiKey) ? _options.ApiKey : _openAiOptions.ApiKey;

    /// <summary>
    /// Returns true when chat completion is properly configured (Ollama endpoint or OpenAI key).
    /// </summary>
    public bool IsChatCompletionConfigured =>
        (_options.Provider.Equals("Ollama", StringComparison.OrdinalIgnoreCase)
         && !string.IsNullOrEmpty(_options.OllamaEndpoint))
        || !string.IsNullOrEmpty(ResolvedApiKey);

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
        kernel.Plugins.AddFromObject(
            new LoanProductPlugin(_unitOfWork, _loggerFactory.CreateLogger<LoanProductPlugin>()),
            "LoanProducts");
        kernel.Plugins.AddFromObject(
            new EligibilityPlugin(
                _unitOfWork,
                _currentUser,
                _loggerFactory.CreateLogger<EligibilityPlugin>()),
            "Eligibility");
        // Personalised plugin — §2.4 of docs/readiness/06_AI_AND_CONFIGURATION.md.
        // Every function resolves the borrower from ICurrentUser; we never
        // trust a user id coming from LLM tool arguments.
        kernel.Plugins.AddFromObject(
            new BorrowerProfilePlugin(
                _unitOfWork,
                _currentUser,
                _loggerFactory.CreateLogger<BorrowerProfilePlugin>()),
            "BorrowerProfile");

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

        var apiKey = ResolvedApiKey;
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
