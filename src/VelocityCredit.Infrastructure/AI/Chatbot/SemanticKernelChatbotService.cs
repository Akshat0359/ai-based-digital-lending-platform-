using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.OpenAI;
using VelocityCredit.Application.Abstractions.AI;
using VelocityCredit.Infrastructure.Options;

namespace VelocityCredit.Infrastructure.AI.Chatbot;

/// <summary>
/// Semantic Kernel-based chatbot service.
/// Supports function calling via registered plugins (EMI Calculator, FAQ, etc.).
/// Falls back to a helpful message when the LLM API is unavailable.
/// </summary>
public sealed class SemanticKernelChatbotService : IChatbotService
{
    private readonly ChatbotKernelFactory _kernelFactory;
    private readonly ChatbotOptions _options;
    private readonly ILogger<SemanticKernelChatbotService> _logger;

    private const string SystemPrompt =
        """
        You are VelocityCredit AI Assistant, a helpful and professional chatbot for an Indian lending platform.
        You help users with:
        - Loan product information and eligibility
        - EMI calculations
        - Understanding credit scores and financial health
        - Document requirements and application process
        - General FAQ about loans and credit
        
        Always be polite, use Indian Rupee (₹) for currency, and provide accurate information.
        If you're unsure, use the available tools to look up information.
        Keep responses concise and actionable.
        """;

    public SemanticKernelChatbotService(
        ChatbotKernelFactory kernelFactory,
        IOptions<AiOptions> aiOptions,
        ILogger<SemanticKernelChatbotService> logger)
    {
        _kernelFactory = kernelFactory;
        _options = aiOptions.Value.Chatbot;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<ChatbotResponse> ChatAsync(
        string userId,
        string message,
        List<ChatMessageDto>? history = null,
        CancellationToken cancellationToken = default)
    {
        if (!_kernelFactory.IsChatCompletionConfigured)
        {
            _logger.LogDebug(
                "Chat completion not configured, using FAQ fallback for user {UserId}", userId);
            return CreateFallbackResponse(message);
        }

        try
        {
            var kernel = _kernelFactory.CreateKernel();
            var chatService = kernel.GetRequiredService<IChatCompletionService>();
            var chatHistory = BuildChatHistory(message, history);

            var settings = new OpenAIPromptExecutionSettings
            {
                MaxTokens = _options.MaxTokens,
                Temperature = _options.Temperature,
                FunctionChoiceBehavior = FunctionChoiceBehavior.Auto()
            };

            var response = await chatService.GetChatMessageContentAsync(
                chatHistory, settings, kernel, cancellationToken);

            var toolsUsed = ExtractToolsUsed(chatHistory);

            _logger.LogDebug(
                "Chatbot response for user {UserId}: {ToolCount} tools used",
                userId, toolsUsed.Count);

            return new ChatbotResponse(
                response.Content ?? "I'm sorry, I couldn't generate a response.",
                toolsUsed);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "LLM API unavailable for user {UserId}", userId);
            return CreateFallbackResponse(message);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Chatbot error for user {UserId}", userId);
            return new ChatbotResponse(
                "I'm experiencing technical difficulties. Please try again shortly.",
                []);
        }
    }

    private ChatHistory BuildChatHistory(string message, List<ChatMessageDto>? history)
    {
        var chatHistory = new ChatHistory(SystemPrompt);

        if (history is { Count: > 0 })
        {
            foreach (var msg in history)
            {
                if (msg.Role.Equals("user", StringComparison.OrdinalIgnoreCase))
                    chatHistory.AddUserMessage(msg.Content);
                else
                    chatHistory.AddAssistantMessage(msg.Content);
            }
        }

        chatHistory.AddUserMessage(message);
        return chatHistory;
    }

    private static List<string> ExtractToolsUsed(ChatHistory chatHistory)
    {
        var tools = new List<string>();
        foreach (var msg in chatHistory)
        {
            if (msg.Role == AuthorRole.Tool && msg.Metadata != null)
            {
                if (msg.Metadata.TryGetValue("ChatCompletionsFunctionToolCall.Name", out var name)
                    && name is string toolName)
                {
                    tools.Add(toolName);
                }
            }
        }
        return tools;
    }

    /// <summary>
    /// Returns a helpful response when the LLM API is unavailable.
    /// Uses the FAQ plugin directly for keyword matching.
    /// </summary>
    private static ChatbotResponse CreateFallbackResponse(string message)
    {
        var faq = new Plugins.FaqPlugin();
        var faqAnswer = faq.SearchFaq(message);

        var response = faqAnswer.StartsWith("I couldn't find")
            ? "I'm currently unable to connect to the AI service. " +
              "Please try again later, or visit our help center for immediate assistance."
            : $"Based on our FAQ: {faqAnswer}";

        return new ChatbotResponse(response, ["fallback_faq"]);
    }
}
