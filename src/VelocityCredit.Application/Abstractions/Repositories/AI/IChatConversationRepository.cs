using VelocityCredit.Domain.Entities.AI;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Abstractions.Repositories.AI;

/// <summary>Repository for chat conversation data access.</summary>
public interface IChatConversationRepository
{
    Task<ChatConversation?> GetByIdAsync(
        Guid id, CancellationToken cancellationToken = default);

    Task<ChatConversation?> GetByIdWithMessagesAsync(
        Guid id, CancellationToken cancellationToken = default);

    Task<List<ChatConversation>> GetByUserIdAsync(
        string userId, int page, int pageSize,
        CancellationToken cancellationToken = default);

    Task<int> GetActiveCountByUserIdAsync(
        string userId, CancellationToken cancellationToken = default);

    Task<ChatConversation> AddAsync(
        ChatConversation conversation, CancellationToken cancellationToken = default);

    Task UpdateAsync(
        ChatConversation conversation, CancellationToken cancellationToken = default);

    Task<List<ChatMessage>> GetMessagesAsync(
        Guid conversationId, int page, int pageSize,
        CancellationToken cancellationToken = default);

    Task<ChatMessage> AddMessageAsync(
        ChatMessage message, CancellationToken cancellationToken = default);

    /// <summary>Returns the total number of conversations across all users.</summary>
    Task<int> GetTotalConversationCountAsync(CancellationToken cancellationToken = default);

    /// <summary>Returns the total number of chat messages across all conversations.</summary>
    Task<int> GetTotalMessageCountAsync(CancellationToken cancellationToken = default);
}
