using MediatR;
using VelocityCredit.Contracts.AI;

namespace VelocityCredit.Application.AI.Queries.GetChatMessages;

/// <summary>
/// Query to get paginated messages for a conversation.
/// Ownership is validated against ICurrentUser. Excludes System role messages.
/// </summary>
public record GetChatMessagesQuery(
    Guid ConversationId,
    int Page = 1,
    int PageSize = 50
) : IRequest<List<ChatMessageDisplayDto>>;
