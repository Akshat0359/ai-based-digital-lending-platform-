using VelocityCredit.Domain.Entities.AI;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace VelocityCredit.Infrastructure.Persistence.Configurations.AI;

public class ChatConversationConfiguration : IEntityTypeConfiguration<ChatConversation>
{
    public void Configure(EntityTypeBuilder<ChatConversation> b)
    {
        b.ToTable("ChatConversations");
        b.HasKey(x => x.Id);

        b.Property(x => x.UserId).HasMaxLength(450).IsRequired();
        b.Property(x => x.Title).HasMaxLength(100);

        b.HasMany(x => x.Messages).WithOne(x => x.Conversation)
            .HasForeignKey(x => x.ConversationId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasIndex(x => new { x.UserId, x.Status });

        b.Property(x => x.RowVersion).IsRowVersion();
    }
}
