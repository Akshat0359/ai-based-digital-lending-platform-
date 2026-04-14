using MediatR;
using VelocityCredit.Contracts.AI;

namespace VelocityCredit.Application.AI.Queries.GetChatConversations;

/// <summary>
/// Query to get a paginated list of the current authenticated user's chat conversations.
/// </summary>
public record GetChatConversationsQuery(
    int Page = 1,
    int PageSize = 20
) : IRequest<List<ChatConversationDto>>;
