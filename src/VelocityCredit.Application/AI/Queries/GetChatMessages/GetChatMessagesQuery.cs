using MediatR;
using VelocityCredit.Contracts.AI;

namespace VelocityCredit.Application.AI.Queries.GetChatMessages;

/// <summary>
/// Query to get paginated messages for a conversation.
/// Excludes System role messages.
/// </summary>
public record GetChatMessagesQuery(
    string UserId,
    Guid ConversationId,
    int Page = 1,
    int PageSize = 50
) : IRequest<List<ChatMessageDisplayDto>>;
