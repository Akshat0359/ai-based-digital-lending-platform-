using System.Text.Json;
using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.AI;

namespace VelocityCredit.Application.AI.Queries.GetChatMessages;

public class GetChatMessagesQueryHandler
    : BaseCommandHandler, IRequestHandler<GetChatMessagesQuery, List<ChatMessageDisplayDto>>
{
    private readonly IUnitOfWork _unitOfWork;

    public GetChatMessagesQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<GetChatMessagesQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<List<ChatMessageDisplayDto>> Handle(
        GetChatMessagesQuery request,
        CancellationToken cancellationToken)
    {
        // Validate ownership
        var conversation = await _unitOfWork.ChatConversations
            .GetByIdAsync(request.ConversationId, cancellationToken);

        if (conversation is null || conversation.UserId != request.UserId)
            return [];

        var messages = await _unitOfWork.ChatConversations
            .GetMessagesAsync(request.ConversationId, request.Page, request.PageSize,
                cancellationToken);

        return messages.Select(m =>
        {
            List<string>? toolsUsed = null;
            if (!string.IsNullOrEmpty(m.ToolsUsed))
            {
                try { toolsUsed = JsonSerializer.Deserialize<List<string>>(m.ToolsUsed); }
                catch { /* ignore malformed JSON */ }
            }

            return new ChatMessageDisplayDto
            {
                Id = m.Id,
                Role = m.Role.ToString().ToLowerInvariant(),
                Content = m.Content,
                SentAt = m.SentAt,
                ToolsUsed = toolsUsed
            };
        }).ToList();
    }
}
