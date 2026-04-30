using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VelocityCredit.Domain.Entities.Admin;

namespace VelocityCredit.Infrastructure.Persistence.Configurations.Admin;

/// <summary>
/// EF Core mapping for <see cref="WebhookEvent"/> — the inbound Razorpay
/// webhook audit log. Phase 02 §17.1.
/// </summary>
public class WebhookEventConfiguration : IEntityTypeConfiguration<WebhookEvent>
{
    public void Configure(EntityTypeBuilder<WebhookEvent> b)
    {
        b.ToTable("WebhookEvents");
        b.HasKey(x => x.Id);

        b.Property(x => x.RazorpayEventId)
            .IsRequired()
            .HasMaxLength(100);

        b.Property(x => x.EventType)
            .IsRequired()
            .HasMaxLength(64);

        b.Property(x => x.AccountId)
            .HasMaxLength(64);

        // Razorpay event payloads are well under 64KB (the entity invariant
        // enforces it on Receive). nvarchar(max) keeps headroom.
        b.Property(x => x.RawBody)
            .IsRequired()
            .HasColumnType("nvarchar(max)");

        b.Property(x => x.Signature)
            .IsRequired()
            .HasMaxLength(256);

        b.Property(x => x.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);

        b.Property(x => x.LastError)
            .HasMaxLength(WebhookEvent.MaxLastErrorChars);

        b.Property(x => x.RelatedEntityType)
            .HasMaxLength(64);

        b.Property(x => x.ReceivedAt)
            .IsRequired();

        // Idempotency: duplicate inserts are caught and treated as Skipped.
        b.HasIndex(x => x.RazorpayEventId)
            .IsUnique()
            .HasDatabaseName("IX_WebhookEvents_RazorpayEventId");

        // Inbox query: most recent first, filtered by status.
        b.HasIndex(x => new { x.Status, x.ReceivedAt })
            .HasDatabaseName("IX_WebhookEvents_Status_ReceivedAt");

        // Per-event-type analytics.
        b.HasIndex(x => new { x.EventType, x.ReceivedAt })
            .HasDatabaseName("IX_WebhookEvents_EventType_ReceivedAt");

        b.Property(x => x.RowVersion).IsRowVersion();

        // Phase 02 §17.1: soft-delete is disabled for this audit log;
        // BaseEntity's IsDeleted column remains for schema uniformity but
        // ApplicationDbContext.ApplySoftDeleteTransform never inserts any
        // delete markers because the dispatcher and admin commands never
        // remove rows.
    }
}
