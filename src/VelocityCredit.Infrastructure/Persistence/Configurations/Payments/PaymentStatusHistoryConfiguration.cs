using VelocityCredit.Domain.Entities.Payments;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace VelocityCredit.Infrastructure.Persistence.Configurations.Payments;

/// <summary>
/// Configuration for the append-only PaymentStatusHistory audit log.
/// Does NOT apply soft-delete filters — these records are immutable.
/// </summary>
public class PaymentStatusHistoryConfiguration : IEntityTypeConfiguration<PaymentStatusHistory>
{
    public void Configure(EntityTypeBuilder<PaymentStatusHistory> b)
    {
        b.ToTable("PaymentStatusHistory");
        b.HasKey(x => x.Id);

        b.Property(x => x.ChangedBy).HasMaxLength(100).IsRequired();
        b.Property(x => x.Notes).HasMaxLength(500);

        b.HasIndex(x => x.PaymentId);
    }
}
