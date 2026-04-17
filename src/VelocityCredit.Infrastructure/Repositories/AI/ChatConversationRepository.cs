using VelocityCredit.Application.Abstractions.Repositories.AI;
using VelocityCredit.Domain.Entities.AI;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace VelocityCredit.Infrastructure.Repositories.AI;

public class ChatConversationRepository : BaseRepository<ChatConversation>, IChatConversationRepository
{
    public ChatConversationRepository(ApplicationDbContext context) : base(context) { }

    public async Task<ChatConversation?> GetByIdAsync(
        Guid id, CancellationToken cancellationToken = default) =>
        await DbSet.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public async Task<ChatConversation?> GetByIdWithMessagesAsync(
        Guid id, CancellationToken cancellationToken = default) =>
        await DbSet.Include(c => c.Messages)
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public async Task<List<ChatConversation>> GetByUserIdAsync(
        string userId, int page, int pageSize,
        CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking()
            .Where(c => c.UserId == userId)
            .OrderByDescending(c => c.LastMessageAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

    public async Task<int> GetActiveCountByUserIdAsync(
        string userId, CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking()
            .CountAsync(c => c.UserId == userId && c.Status == ConversationStatus.Active,
                cancellationToken);

    public Task<ChatConversation> AddAsync(
        ChatConversation conversation, CancellationToken cancellationToken = default)
    {
        DbSet.Add(conversation);
        return Task.FromResult(conversation);
    }

    public Task UpdateAsync(
        ChatConversation conversation, CancellationToken cancellationToken = default)
    {
        DbSet.Update(conversation);
        return Task.CompletedTask;
    }

    public async Task<List<ChatMessage>> GetMessagesAsync(
        Guid conversationId, int page, int pageSize,
        CancellationToken cancellationToken = default) =>
        await Context.Set<ChatMessage>().AsNoTracking()
            .Where(m => m.ConversationId == conversationId && m.Role != ChatRole.System)
            .OrderByDescending(m => m.SentAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

    public Task<ChatMessage> AddMessageAsync(
        ChatMessage message, CancellationToken cancellationToken = default)
    {
        Context.Set<ChatMessage>().Add(message);
        return Task.FromResult(message);
    }

    public async Task<int> GetTotalConversationCountAsync(CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking().CountAsync(cancellationToken);

    public async Task<int> GetTotalMessageCountAsync(CancellationToken cancellationToken = default) =>
        await Context.Set<ChatMessage>().AsNoTracking()
            .CountAsync(m => m.Role != ChatRole.System, cancellationToken);
}
