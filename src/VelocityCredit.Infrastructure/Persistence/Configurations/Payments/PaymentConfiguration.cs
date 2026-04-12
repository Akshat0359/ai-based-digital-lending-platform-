using VelocityCredit.Domain.Entities.Payments;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace VelocityCredit.Infrastructure.Persistence.Configurations.Payments;

public class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> b)
    {
        b.ToTable("Payments");
        b.HasKey(x => x.Id);

        b.Property(x => x.PaymentNumber).HasMaxLength(25).IsRequired();
        b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        b.Property(x => x.Receipt).HasMaxLength(100).IsRequired();
        b.Property(x => x.PaymentMethod).HasMaxLength(50);
        b.Property(x => x.PaymentMethodDetail).HasMaxLength(200);
        b.Property(x => x.RazorpayOrderId).HasMaxLength(100);
        b.Property(x => x.RazorpayPaymentId).HasMaxLength(100);
        b.Property(x => x.RazorpaySignature).HasMaxLength(200);
        b.Property(x => x.FailureReason).HasMaxLength(500);
        b.Property(x => x.RefundId).HasMaxLength(100);
        b.Property(x => x.OrchestrationAudit).HasColumnType("nvarchar(max)");
        b.Property(x => x.ReconciliationNotes).HasMaxLength(500);

        // Money columns
        b.Property(x => x.Amount).HasPrecision(18, 2);
        b.Property(x => x.RefundAmount).HasPrecision(18, 2);
        b.Property(x => x.GatewayFee).HasPrecision(18, 4);
        b.Property(x => x.GatewayTax).HasPrecision(18, 4);

        // Indexes
        b.HasIndex(x => x.PaymentNumber).IsUnique();
        b.HasIndex(x => x.RazorpayOrderId).IsUnique().HasFilter("[RazorpayOrderId] IS NOT NULL");
        b.HasIndex(x => x.RazorpayPaymentId).IsUnique().HasFilter("[RazorpayPaymentId] IS NOT NULL");
        b.HasIndex(x => x.Receipt).IsUnique();
        b.HasIndex(x => new { x.BorrowerId, x.Status });
        b.HasIndex(x => x.LoanId);
        b.HasIndex(x => x.EmiId);
        b.HasIndex(x => new { x.Status, x.InitiatedAt });

        // Navigation
        b.HasMany(x => x.StatusHistory)
            .WithOne(x => x.Payment)
            .HasForeignKey(x => x.PaymentId)
            .OnDelete(DeleteBehavior.Cascade);

        b.Property(x => x.RowVersion).IsRowVersion();
    }
}
