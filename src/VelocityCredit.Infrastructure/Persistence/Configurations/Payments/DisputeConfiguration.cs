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
        b.Property(x => x.Resolution).HasMaxLength(500);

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
