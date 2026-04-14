using MediatR;
using VelocityCredit.Contracts.AI;

namespace VelocityCredit.Application.AI.Queries.GetChatConversations;

/// <summary>
/// Query to get paginated list of a user's chat conversations.
/// </summary>
public record GetChatConversationsQuery(
    string UserId,
    int Page = 1,
    int PageSize = 20
) : IRequest<List<ChatConversationDto>>;
