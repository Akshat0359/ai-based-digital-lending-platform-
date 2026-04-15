using VelocityCredit.Domain.Entities.Admin;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace VelocityCredit.Infrastructure.Persistence.Configurations.Admin;

public class DashboardSnapshotConfiguration : IEntityTypeConfiguration<DashboardSnapshot>
{
    public void Configure(EntityTypeBuilder<DashboardSnapshot> b)
    {
        b.ToTable("DashboardSnapshots");
        b.HasKey(x => x.Id);

        // Unique index on snapshot date
        b.HasIndex(x => x.SnapshotDate).IsUnique();

        // JSON columns
        b.Property(x => x.ApplicationsPipeline).HasColumnType("nvarchar(2000)");
        b.Property(x => x.PortfolioBreakdown).HasColumnType("nvarchar(2000)");

        // Monetary decimals — precision(18,2)
        b.Property(x => x.TotalDisbursedAmount).HasPrecision(18, 2);
        b.Property(x => x.MonthlyDisbursedAmount).HasPrecision(18, 2);
        b.Property(x => x.EmiExpectedThisMonth).HasPrecision(18, 2);
        b.Property(x => x.EmiCollectedThisMonth).HasPrecision(18, 2);
        b.Property(x => x.EmiOverdueAmount).HasPrecision(18, 2);
        b.Property(x => x.RevenueThisMonth).HasPrecision(18, 2);
        b.Property(x => x.RevenueThisQuarter).HasPrecision(18, 2);
        b.Property(x => x.RevenueThisYear).HasPrecision(18, 2);

        // Rate decimals — precision(5,2)
        b.Property(x => x.DefaultRate).HasPrecision(5, 2);
        b.Property(x => x.CollectionEfficiency).HasPrecision(5, 2);

        b.Property(x => x.RowVersion).IsRowVersion();
    }
}
