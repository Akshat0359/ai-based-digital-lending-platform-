using VelocityCredit.Domain.Entities.Admin;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace VelocityCredit.Infrastructure.Persistence.Configurations.Admin;

public class ReconciliationItemConfiguration : IEntityTypeConfiguration<ReconciliationItem>
{
    public void Configure(EntityTypeBuilder<ReconciliationItem> b)
    {
        b.ToTable("ReconciliationItems");
        b.HasKey(x => x.Id);

        b.Property(x => x.RazorpayPaymentId).HasMaxLength(50);
        b.Property(x => x.RazorpaySettlementId).HasMaxLength(50);
        b.Property(x => x.PaymentNumber).HasMaxLength(30);
        b.Property(x => x.LoanNumber).HasMaxLength(30);
        b.Property(x => x.BorrowerName).HasMaxLength(200);
        b.Property(x => x.ResolutionNotes).HasMaxLength(1000);

        b.Property(x => x.MatchStatus).HasConversion<int>();
        b.Property(x => x.Resolution).HasConversion<int>();

        // Decimal precision
        b.Property(x => x.ExpectedAmount).HasPrecision(18, 2);
        b.Property(x => x.ActualAmount).HasPrecision(18, 2);
        b.Property(x => x.Difference).HasPrecision(18, 2);
        b.Property(x => x.RazorpayFee).HasPrecision(18, 4);
        b.Property(x => x.RazorpayTax).HasPrecision(18, 4);

        // Indexes
        b.HasIndex(x => x.PaymentId)
            .HasFilter("[PaymentId] IS NOT NULL");

        b.HasIndex(x => new { x.ReportId, x.MatchStatus });
        b.HasIndex(x => new { x.ReportId, x.Resolution });

        b.Property(x => x.RowVersion).IsRowVersion();
    }
}
