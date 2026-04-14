using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.AI;

namespace VelocityCredit.Application.AI.Queries.SendChatMessage;

/// <summary>
/// Query to send a message to the AI chatbot and get a response.
/// Creates or continues a conversation. User identity is derived from ICurrentUser.
/// </summary>
public record SendChatMessageQuery(
    string Message,
    Guid? ConversationId,
    List<ChatHistoryItem>? History
) : IRequest<Result<ChatResponseDto>>;
