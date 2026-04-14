using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.AI;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.AI;
using VelocityCredit.Domain.Entities.AI;

namespace VelocityCredit.Application.AI.Queries.SendChatMessage;

public class SendChatMessageQueryHandler
    : BaseCommandHandler, IRequestHandler<SendChatMessageQuery, Result<ChatResponseDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IChatbotService _chatbotService;

    public SendChatMessageQueryHandler(
        IUnitOfWork unitOfWork,
        IChatbotService chatbotService,
        ICurrentUser currentUser,
        ILogger<SendChatMessageQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
        _chatbotService = chatbotService;
    }

    public async Task<Result<ChatResponseDto>> Handle(
        SendChatMessageQuery request,
        CancellationToken cancellationToken)
    {
        ChatConversation conversation;

        // 1. Load or create conversation
        if (request.ConversationId.HasValue)
        {
            var existing = await _unitOfWork.ChatConversations
                .GetByIdAsync(request.ConversationId.Value, cancellationToken);
            if (existing is null)
                return Result<ChatResponseDto>.Failure("Conversation not found.");
            if (existing.UserId != request.UserId)
                return Result<ChatResponseDto>.Failure("Access denied.");
            if (!existing.CanAcceptMessage())
                return Result<ChatResponseDto>.Failure(
                    "Conversation has reached the maximum message limit. Please start a new conversation.");
            conversation = existing;
        }
        else
        {
            // Check active conversation limit
            var activeCount = await _unitOfWork.ChatConversations
                .GetActiveCountByUserIdAsync(request.UserId, cancellationToken);
            if (activeCount >= 50)
                return Result<ChatResponseDto>.Failure(
                    "Maximum active conversations reached. Please archive an existing conversation first.");

            conversation = ChatConversation.Create(request.UserId, request.Message);
            await _unitOfWork.ChatConversations.AddAsync(conversation, cancellationToken);
        }

        // 2. Call chatbot service
        var history = request.History?.Select(h =>
            new Application.Abstractions.AI.ChatMessageDto(h.Role, h.Content)).ToList();

        ChatBotResponse chatResponse;
        try
        {
            chatResponse = await _chatbotService.ChatAsync(
                request.UserId, request.Message, history, cancellationToken);
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Chatbot service failed for user {UserId}", request.UserId);
            return Result<ChatResponseDto>.Failure(
                "I'm temporarily unavailable. Please try again in a moment, or contact support@velocitycredit.com.");
        }

        // 3. Persist messages
        var userMessage = ChatMessage.CreateUserMessage(conversation.Id, request.Message);
        await _unitOfWork.ChatConversations.AddMessageAsync(userMessage, cancellationToken);
        conversation.RecordMessage();

        var toolsJson = chatResponse.ToolsUsed.Count > 0
            ? System.Text.Json.JsonSerializer.Serialize(chatResponse.ToolsUsed)
            : null;
        var assistantMessage = ChatMessage.CreateAssistantMessage(
            conversation.Id, chatResponse.Message, toolsJson);
        await _unitOfWork.ChatConversations.AddMessageAsync(assistantMessage, cancellationToken);
        conversation.RecordMessage();

        await _unitOfWork.ChatConversations.UpdateAsync(conversation, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<ChatResponseDto>.Success(new ChatResponseDto
        {
            ConversationId = conversation.Id,
            Message = chatResponse.Message,
            ToolsUsed = chatResponse.ToolsUsed,
            Timestamp = assistantMessage.SentAt
        });
    }
}
