using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.AI;

namespace VelocityCredit.Application.AI.Queries.GetChatConversations;

public class GetChatConversationsQueryHandler
    : BaseCommandHandler, IRequestHandler<GetChatConversationsQuery, List<ChatConversationDto>>
{
    private readonly IUnitOfWork _unitOfWork;

    public GetChatConversationsQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<GetChatConversationsQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<List<ChatConversationDto>> Handle(
        GetChatConversationsQuery request,
        CancellationToken cancellationToken)
    {
        var userId = CurrentUser.UserId;
        if (string.IsNullOrEmpty(userId))
            return [];

        var conversations = await _unitOfWork.ChatConversations
            .GetByUserIdAsync(userId, request.Page, request.PageSize, cancellationToken);

        return conversations.Select(c => new ChatConversationDto
        {
            Id = c.Id,
            Title = c.Title,
            StartedAt = c.StartedAt,
            LastMessageAt = c.LastMessageAt,
            MessageCount = c.MessageCount
        }).ToList();
    }
}
