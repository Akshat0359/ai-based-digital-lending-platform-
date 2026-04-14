using VelocityCredit.Contracts.AI;
using VelocityCredit.Contracts.Common;
using Microsoft.Extensions.Logging;

namespace VelocityCredit.ApiClient.Services;

/// <summary>
/// API client for AI chatbot endpoints.
/// </summary>
public sealed class ChatbotApiClient : ApiClientServiceBase, IChatbotApiClient
{
    public ChatbotApiClient(HttpClient httpClient, ILogger<ChatbotApiClient> logger)
        : base(httpClient, logger)
    {
    }

    /// <inheritdoc/>
    protected override string BasePath => "api/v1/chatbot";

    /// <inheritdoc/>
    public Task<ApiResponse<ChatResponseDto>> SendMessageAsync(
        ChatRequest request,
        CancellationToken cancellationToken = default)
        => PostAsync<ChatRequest, ChatResponseDto>(
            "message", request, cancellationToken);

    /// <inheritdoc/>
    public Task<ApiResponse<List<ChatConversationDto>>> GetConversationsAsync(
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
        => GetAsync<List<ChatConversationDto>>(
            $"conversations?page={page}&pageSize={pageSize}", cancellationToken);

    /// <inheritdoc/>
    public Task<ApiResponse<List<ChatMessageDisplayDto>>> GetConversationMessagesAsync(
        Guid conversationId,
        int page = 1,
        int pageSize = 50,
        CancellationToken cancellationToken = default)
        => GetAsync<List<ChatMessageDisplayDto>>(
            $"conversations/{conversationId}/messages?page={page}&pageSize={pageSize}",
            cancellationToken);
}
