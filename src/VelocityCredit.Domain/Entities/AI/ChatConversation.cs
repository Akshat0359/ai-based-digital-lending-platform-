using VelocityCredit.Domain.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Domain.Entities.AI;

/// <summary>
/// Represents a chatbot conversation. User-scoped — a user can ONLY access their own.
/// Maximum 100 messages per conversation; maximum 50 active conversations per user.
/// </summary>
public class ChatConversation : BaseEntity
{
    public string UserId { get; set; } = string.Empty;

    /// <summary>Auto-generated from first message, max 100 chars.</summary>
    public string Title { get; set; } = string.Empty;

    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset LastMessageAt { get; set; }
    public int MessageCount { get; set; }
    public ConversationStatus Status { get; set; } = ConversationStatus.Active;

    // ── Navigation ────────────────────────────────────────────────────────────
    public ICollection<ChatMessage> Messages { get; set; } = new List<ChatMessage>();

    // ── Domain Methods ────────────────────────────────────────────────────────

    /// <summary>
    /// Creates a new conversation for the given user.
    /// Title is derived from the first message (truncated to 100 chars).
    /// </summary>
    public static ChatConversation Create(string userId, string firstMessage)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        ArgumentException.ThrowIfNullOrWhiteSpace(firstMessage);

        var now = DateTimeOffset.UtcNow;
        var title = firstMessage.Length > 100 ? firstMessage[..100] : firstMessage;

        return new ChatConversation
        {
            UserId = userId,
            Title = title,
            StartedAt = now,
            LastMessageAt = now,
            MessageCount = 0,
            Status = ConversationStatus.Active
        };
    }

    /// <summary>Updates conversation metadata after a new message is added.</summary>
    public void RecordMessage()
    {
        MessageCount++;
        LastMessageAt = DateTimeOffset.UtcNow;
    }

    /// <summary>Returns true if the conversation can accept more messages.</summary>
    public bool CanAcceptMessage(int maxMessages = 100) => MessageCount < maxMessages;

    /// <summary>Archives the conversation.</summary>
    public void Archive()
    {
        Status = ConversationStatus.Archived;
    }
}
