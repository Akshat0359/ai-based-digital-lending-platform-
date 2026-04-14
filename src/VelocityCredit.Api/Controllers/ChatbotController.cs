using VelocityCredit.Api.Authorization;
using VelocityCredit.Application.AI.Queries.GetChatConversations;
using VelocityCredit.Application.AI.Queries.GetChatMessages;
using VelocityCredit.Application.AI.Queries.SendChatMessage;
using VelocityCredit.Contracts.AI;
using VelocityCredit.Contracts.Common;
using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace VelocityCredit.Api.Controllers;

/// <summary>
/// AI chatbot endpoints for sending messages and managing conversations.
/// </summary>
[ApiController]
[Route("api/v{version:apiVersion}/chatbot")]
[ApiVersion("1.0")]
[Authorize(Policy = PolicyNames.AI.Chatbot)]
[Produces("application/json")]
public partial class ChatbotController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ILogger<ChatbotController> _logger;

    public ChatbotController(IMediator mediator, ILogger<ChatbotController> logger)
    {
        _mediator = mediator;
        _logger = logger;
    }

    /// <summary>
    /// Send a message to the AI chatbot and get a response.
    /// Creates a new conversation if conversationId is not provided.
    /// </summary>
    /// <response code="200">Chat response with assistant message.</response>
    /// <response code="400">Invalid message or rate limit exceeded.</response>
    [HttpPost("message")]
    [ProducesResponseType(typeof(ApiResponse<ChatResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SendMessage(
        [FromBody] ChatRequest request,
        CancellationToken cancellationToken)
    {
        LogSendingMessage(request.ConversationId);
        var query = new SendChatMessageQuery(
            request.Message, request.ConversationId, request.History);

        var result = await _mediator.Send(query, cancellationToken);
        if (result.IsFailure)
            return BadRequest(ApiResponse<object>.Fail(result.Error!));

        return Ok(ApiResponse<ChatResponseDto>.Ok(
            result.Value!, "Message processed successfully"));
    }

    /// <summary>
    /// List the current user's chat conversations, most recent first.
    /// </summary>
    /// <response code="200">List of conversations.</response>
    [HttpGet("conversations")]
    [ProducesResponseType(typeof(ApiResponse<List<ChatConversationDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetConversations(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        LogGettingConversations();
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var result = await _mediator.Send(
            new GetChatConversationsQuery(page, pageSize), cancellationToken);

        return Ok(ApiResponse<List<ChatConversationDto>>.Ok(
            result, "Conversations retrieved successfully"));
    }

    /// <summary>
    /// Get messages in a conversation. Excludes system role messages.
    /// </summary>
    /// <response code="200">List of messages.</response>
    [HttpGet("conversations/{conversationId:guid}/messages")]
    [ProducesResponseType(typeof(ApiResponse<List<ChatMessageDisplayDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetConversationMessages(
        Guid conversationId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        LogGettingMessages(conversationId);
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var result = await _mediator.Send(
            new GetChatMessagesQuery(conversationId, page, pageSize), cancellationToken);

        return Ok(ApiResponse<List<ChatMessageDisplayDto>>.Ok(
            result, "Messages retrieved successfully"));
    }

    #region Logging

    [LoggerMessage(Level = LogLevel.Information, Message = "Sending chat message (conversation: {ConversationId})")]
    private partial void LogSendingMessage(Guid? conversationId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Getting chat conversations for current user")]
    private partial void LogGettingConversations();

    [LoggerMessage(Level = LogLevel.Information, Message = "Getting messages for conversation {ConversationId}")]
    private partial void LogGettingMessages(Guid conversationId);

    #endregion
}
