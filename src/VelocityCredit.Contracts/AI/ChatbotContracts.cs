namespace VelocityCredit.Contracts.AI;

/// <summary>Request to send a chat message.</summary>
public record ChatRequest
{
    public string Message { get; init; } = string.Empty;
    public Guid? ConversationId { get; init; }
    public List<ChatHistoryItem>? History { get; init; }
}

/// <summary>A chat history item for context.</summary>
public record ChatHistoryItem
{
    public string Role { get; init; } = string.Empty;
    public string Content { get; init; } = string.Empty;
}

/// <summary>Chat response from the AI assistant.</summary>
public record ChatResponseDto
{
    public Guid ConversationId { get; init; }
    public string Message { get; init; } = string.Empty;
    public List<string> ToolsUsed { get; init; } = [];
    public DateTimeOffset Timestamp { get; init; }
}

/// <summary>Summary of a conversation for listing.</summary>
public record ChatConversationDto
{
    public Guid Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public DateTimeOffset StartedAt { get; init; }
    public DateTimeOffset LastMessageAt { get; init; }
    public int MessageCount { get; init; }
}

/// <summary>A chat message for display (excludes System role).</summary>
public record ChatMessageDisplayDto
{
    public Guid Id { get; init; }
    public string Role { get; init; } = string.Empty;
    public string Content { get; init; } = string.Empty;
    public DateTimeOffset SentAt { get; init; }
    public List<string>? ToolsUsed { get; init; }
}
