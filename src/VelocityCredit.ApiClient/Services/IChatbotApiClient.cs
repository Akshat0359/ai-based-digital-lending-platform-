using VelocityCredit.Contracts.AI;
using VelocityCredit.Contracts.Common;

namespace VelocityCredit.ApiClient.Services;

/// <summary>
/// API client interface for AI chatbot endpoints.
/// </summary>
public interface IChatbotApiClient
{
    /// <summary>Sends a message to the AI chatbot and returns the response.</summary>
    Task<ApiResponse<ChatResponseDto>> SendMessageAsync(
        ChatRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Gets a paginated list of the current user's conversations.</summary>
    Task<ApiResponse<List<ChatConversationDto>>> GetConversationsAsync(
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default);

    /// <summary>Gets messages in a conversation.</summary>
    Task<ApiResponse<List<ChatMessageDisplayDto>>> GetConversationMessagesAsync(
        Guid conversationId,
        int page = 1,
        int pageSize = 50,
        CancellationToken cancellationToken = default);
}
