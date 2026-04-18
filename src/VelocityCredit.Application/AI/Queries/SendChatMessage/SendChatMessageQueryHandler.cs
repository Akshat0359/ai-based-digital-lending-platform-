using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.AI;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.AI;
using VelocityCredit.Domain.Entities.AI;
using VelocityCredit.Domain.Enums;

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
        var userId = CurrentUser.UserId;
        if (string.IsNullOrEmpty(userId))
            return Result<ChatResponseDto>.Failure("User not authenticated.");

        ChatConversation conversation;

        // 1. Load or create conversation
        if (request.ConversationId.HasValue)
        {
            var existing = await _unitOfWork.ChatConversations
                .GetByIdAsync(request.ConversationId.Value, cancellationToken);
            if (existing is null)
                return Result<ChatResponseDto>.Failure("Conversation not found.");
            if (existing.UserId != userId)
                return Result<ChatResponseDto>.Failure("Access denied.");
            if (existing.Status == ConversationStatus.Archived)
                return Result<ChatResponseDto>.Failure(
                    "Cannot send messages to an archived conversation.");
            // Each turn adds 2 messages (user + assistant), check capacity for both
            if (!existing.CanAcceptMessage(maxMessages: 98))
                return Result<ChatResponseDto>.Failure(
                    "Conversation has reached the maximum message limit. Please start a new conversation.");
            conversation = existing;
        }
        else
        {
            // Check active conversation limit
            var activeCount = await _unitOfWork.ChatConversations
                .GetActiveCountByUserIdAsync(userId, cancellationToken);
            if (activeCount >= 50)
                return Result<ChatResponseDto>.Failure(
                    "Maximum active conversations reached. Please archive an existing conversation first.");

            conversation = ChatConversation.Create(userId, request.Message);
            await _unitOfWork.ChatConversations.AddAsync(conversation, cancellationToken);
        }

        // 2. Call chatbot service
        var history = request.History?.Select(h =>
            new Application.Abstractions.AI.ChatMessageDto(h.Role, h.Content)).ToList();

        ChatbotResponse chatResponse;
        try
        {
            chatResponse = await _chatbotService.ChatAsync(
                userId, request.Message, history, cancellationToken);
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Chatbot service failed for user {UserId}", userId);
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

        // Note: do NOT call ChatConversations.UpdateAsync here. The conversation is already
        // tracked by EF — either as Added (new conversation) or Unchanged→Modified (existing,
        // loaded via GetByIdAsync). Calling DbSet.Update on a freshly-Added entity whose Id
        // is generated client-side (Guid.NewGuid) flips its state to Modified, causing EF to
        // emit an UPDATE for a non-existent row → DbUpdateConcurrencyException on the first
        // message. The change tracker picks up RecordMessage() mutations automatically.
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
