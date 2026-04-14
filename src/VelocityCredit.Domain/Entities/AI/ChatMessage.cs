using VelocityCredit.Domain.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Domain.Entities.AI;

/// <summary>
/// A single message in a chatbot conversation.
/// Content max: 4000 chars for user, 8000 for assistant.
/// System messages are never exposed to the API.
/// </summary>
public class ChatMessage : BaseEntity
{
    public const int MaxUserContentLength = 4000;
    public const int MaxAssistantContentLength = 8000;

    public Guid ConversationId { get; set; }
    public ChatRole Role { get; set; }

    /// <summary>Message content. Max 4000 chars (user) or 8000 chars (assistant).</summary>
    public string Content { get; set; } = string.Empty;

    /// <summary>JSON array of tool names invoked (nullable).</summary>
    public string? ToolsUsed { get; set; }

    /// <summary>Token count for cost tracking (nullable).</summary>
    public int? TokensUsed { get; set; }

    public DateTimeOffset SentAt { get; set; }

    // ── Navigation ────────────────────────────────────────────────────────────
    public ChatConversation? Conversation { get; set; }

    // ── Factory Methods ───────────────────────────────────────────────────────

    /// <summary>Creates a user message. Content must be non-empty and ≤ 4000 chars.</summary>
    public static ChatMessage CreateUserMessage(Guid conversationId, string content)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(content);
        if (content.Length > MaxUserContentLength)
            throw new ArgumentException(
                $"User message content cannot exceed {MaxUserContentLength} characters.",
                nameof(content));

        return new ChatMessage
        {
            ConversationId = conversationId,
            Role = ChatRole.User,
            Content = content,
            SentAt = DateTimeOffset.UtcNow
        };
    }

    /// <summary>Creates an assistant response message. Content must be non-empty and ≤ 8000 chars.</summary>
    public static ChatMessage CreateAssistantMessage(
        Guid conversationId,
        string content,
        string? toolsUsed = null,
        int? tokensUsed = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(content);
        if (content.Length > MaxAssistantContentLength)
            throw new ArgumentException(
                $"Assistant message content cannot exceed {MaxAssistantContentLength} characters.",
                nameof(content));

        return new ChatMessage
        {
            ConversationId = conversationId,
            Role = ChatRole.Assistant,
            Content = content,
            ToolsUsed = toolsUsed,
            TokensUsed = tokensUsed,
            SentAt = DateTimeOffset.UtcNow
        };
    }
}
