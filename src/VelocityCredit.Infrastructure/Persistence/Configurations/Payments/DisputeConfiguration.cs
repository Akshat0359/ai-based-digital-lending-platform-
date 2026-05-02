using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VelocityCredit.Domain.Entities.Payments;

namespace VelocityCredit.Infrastructure.Persistence.Configurations.Payments;

/// <summary>
/// EF Core mapping for <see cref="Dispute"/>. Phase 02 §17.1.
/// </summary>
public class DisputeConfiguration : IEntityTypeConfiguration<Dispute>
{
    public void Configure(EntityTypeBuilder<Dispute> b)
    {
        b.ToTable("Disputes");
        b.HasKey(x => x.Id);

        b.Property(x => x.PaymentId).IsRequired();
        b.Property(x => x.Amount).HasPrecision(18, 2).IsRequired();
        b.Property(x => x.Currency).HasMaxLength(3).IsRequired();

        b.Property(x => x.RazorpayDisputeId).HasMaxLength(100).IsRequired();
        b.Property(x => x.Reason).HasMaxLength(100).IsRequired();
        // Phase 04 §27.3 — Resolution is bounded at 512 chars: the spec quotes
        // 512 (a power-of-two aligned cap that comfortably fits the longest
        // canned admin resolution notes seen in production) and FluentValidation
        // mirrors the same limit. Bumped from 500 in the
        // AdjustDisputeResolutionLength migration to match.
        b.Property(x => x.Resolution).HasMaxLength(512);

        b.Property(x => x.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);

        b.Property(x => x.RaisedAt).IsRequired();

        // Razorpay's dispute id is the idempotency key — must be globally unique.
        b.HasIndex(x => x.RazorpayDisputeId)
            .IsUnique()
            .HasDatabaseName("IX_Disputes_RazorpayDisputeId");

        b.HasIndex(x => new { x.PaymentId, x.Status })
            .HasDatabaseName("IX_Disputes_PaymentId_Status");

        b.HasOne(x => x.Payment)
            .WithMany(p => p.Disputes)
            .HasForeignKey(x => x.PaymentId)
            .OnDelete(DeleteBehavior.Restrict);

        b.Property(x => x.RowVersion).IsRowVersion();
    }
}
