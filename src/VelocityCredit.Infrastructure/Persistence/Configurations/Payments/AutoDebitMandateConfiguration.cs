using VelocityCredit.Domain.Entities.Payments;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace VelocityCredit.Infrastructure.Persistence.Configurations.Payments;

public class AutoDebitMandateConfiguration : IEntityTypeConfiguration<AutoDebitMandate>
{
    public void Configure(EntityTypeBuilder<AutoDebitMandate> b)
    {
        b.ToTable("AutoDebitMandates");
        b.HasKey(x => x.Id);

        b.Property(x => x.RazorpaySubscriptionId).HasMaxLength(100);
        b.Property(x => x.RazorpayCustomerId).HasMaxLength(100);
        b.Property(x => x.Frequency).HasMaxLength(20).IsRequired();
        b.Property(x => x.AuthType).HasMaxLength(20);
        b.Property(x => x.BankAccountLast4).HasMaxLength(4);
        b.Property(x => x.CancellationReason).HasMaxLength(500);

        b.Property(x => x.MaxAmount).HasPrecision(18, 2);

        b.HasIndex(x => new { x.LoanId, x.Status });

        b.Property(x => x.RowVersion).IsRowVersion();
    }
}
