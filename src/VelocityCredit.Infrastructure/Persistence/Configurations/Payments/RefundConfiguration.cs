using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VelocityCredit.Domain.Entities.Payments;

namespace VelocityCredit.Infrastructure.Persistence.Configurations.Payments;

/// <summary>
/// EF Core mapping for <see cref="Refund"/>. Phase 02 §17.1 — first-class
/// refund entity replacing the legacy <c>Payment.RefundedAmount</c> column.
/// </summary>
public class RefundConfiguration : IEntityTypeConfiguration<Refund>
{
    public void Configure(EntityTypeBuilder<Refund> b)
    {
        b.ToTable("Refunds");
        b.HasKey(x => x.Id);

        b.Property(x => x.PaymentId).IsRequired();
        b.Property(x => x.Amount).HasPrecision(18, 2).IsRequired();
        b.Property(x => x.Currency).HasMaxLength(3).IsRequired();

        b.Property(x => x.RazorpayRefundId).HasMaxLength(100);
        b.Property(x => x.Reason).HasMaxLength(512).IsRequired();
        b.Property(x => x.FailureReason).HasMaxLength(500);
        b.Property(x => x.ArnNumber).HasMaxLength(100);

        b.Property(x => x.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);

        b.Property(x => x.InitiatedAt).IsRequired();

        // Unique index — Razorpay's refund id is the idempotency key for
        // refund.processed / refund.failed webhook deliveries.
        b.HasIndex(x => x.RazorpayRefundId)
            .IsUnique()
            .HasFilter("[RazorpayRefundId] IS NOT NULL")
            .HasDatabaseName("IX_Refunds_RazorpayRefundId");

        // Lookup by payment + status (e.g. "all pending refunds for payment X")
        b.HasIndex(x => new { x.PaymentId, x.Status })
            .HasDatabaseName("IX_Refunds_PaymentId_Status");

        // FK back to Payment with Restrict on delete — refunds are an audit
        // surface and must outlive cascade.
        b.HasOne(x => x.Payment)
            .WithMany(p => p.Refunds)
            .HasForeignKey(x => x.PaymentId)
            .OnDelete(DeleteBehavior.Restrict);

        b.Property(x => x.RowVersion).IsRowVersion();
    }
}
