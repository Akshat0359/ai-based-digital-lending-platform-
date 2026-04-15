using VelocityCredit.Domain.Entities.Admin;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace VelocityCredit.Infrastructure.Persistence.Configurations.Admin;

public class ReconciliationReportConfiguration : IEntityTypeConfiguration<ReconciliationReport>
{
    public void Configure(EntityTypeBuilder<ReconciliationReport> b)
    {
        b.ToTable("ReconciliationReports");
        b.HasKey(x => x.Id);

        b.Property(x => x.Status).HasConversion<int>();
        b.Property(x => x.ErrorMessage).HasMaxLength(2000);
        b.Property(x => x.RazorpaySettlementIds).HasMaxLength(4000);

        // Decimal precision
        b.Property(x => x.TotalRazorpayAmount).HasPrecision(18, 2);
        b.Property(x => x.TotalDbAmount).HasPrecision(18, 2);
        b.Property(x => x.MatchedAmount).HasPrecision(18, 2);
        b.Property(x => x.UnmatchedInRazorpayAmount).HasPrecision(18, 2);
        b.Property(x => x.MissingInRazorpayAmount).HasPrecision(18, 2);

        // Indexes
        b.HasIndex(x => new { x.PeriodStart, x.PeriodEnd });
        b.HasIndex(x => x.Status);
        b.HasIndex(x => x.GeneratedBy);

        // Navigation
        b.HasMany(x => x.Items)
            .WithOne(x => x.Report)
            .HasForeignKey(x => x.ReportId)
            .OnDelete(DeleteBehavior.Cascade);

        b.Property(x => x.RowVersion).IsRowVersion();
    }
}
