namespace VelocityCredit.Application.Abstractions.AI;

/// <summary>
/// AI chatbot service using Semantic Kernel / OpenAI.
/// Supports function calling via Semantic Kernel plugins.
/// </summary>
public interface IChatbotService
{
    /// <summary>
    /// Send a message to the AI chatbot and receive a response.
    /// </summary>
    Task<ChatbotResponse> ChatAsync(
        string userId,
        string message,
        List<ChatMessageDto>? history = null,
        CancellationToken cancellationToken = default);
}

/// <summary>Response from the chatbot.</summary>
public record ChatbotResponse(
    string Message,
    List<string> ToolsUsed      // Names of Semantic Kernel functions invoked
);

/// <summary>A chat message for history context.</summary>
public record ChatMessageDto(
    string Role,    // "user" or "assistant"
    string Content
);
