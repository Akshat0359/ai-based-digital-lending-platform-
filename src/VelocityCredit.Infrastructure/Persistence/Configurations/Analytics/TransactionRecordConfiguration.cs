using VelocityCredit.Domain.Entities.Analytics;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace VelocityCredit.Infrastructure.Persistence.Configurations.Analytics;

public class TransactionRecordConfiguration : IEntityTypeConfiguration<TransactionRecord>
{
    public void Configure(EntityTypeBuilder<TransactionRecord> b)
    {
        b.ToTable("TransactionRecords");
        b.HasKey(x => x.Id);

        b.Property(x => x.Description).HasMaxLength(500).IsRequired();
        b.Property(x => x.Category).HasMaxLength(50).IsRequired();
        b.Property(x => x.SubCategory).HasMaxLength(50);
        b.Property(x => x.RecurrencePattern).HasMaxLength(20);
        b.Property(x => x.ReferenceNumber).HasMaxLength(100);
        b.Property(x => x.UserCategoryOverride).HasMaxLength(50);

        b.Property(x => x.Amount).HasPrecision(18, 2);
        b.Property(x => x.RunningBalance).HasPrecision(18, 2);
        b.Property(x => x.CategoryConfidence).HasPrecision(3, 2);

        b.HasIndex(x => x.TransactionLogId);
        b.HasIndex(x => new { x.TransactionLogId, x.Category });
        b.HasIndex(x => new { x.TransactionLogId, x.TransactionDate });

        b.Property(x => x.RowVersion).IsRowVersion();
    }
}
