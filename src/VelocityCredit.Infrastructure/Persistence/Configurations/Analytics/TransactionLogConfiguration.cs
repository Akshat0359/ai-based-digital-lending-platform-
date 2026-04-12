using VelocityCredit.Domain.Entities.Analytics;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace VelocityCredit.Infrastructure.Persistence.Configurations.Analytics;

public class TransactionLogConfiguration : IEntityTypeConfiguration<TransactionLog>
{
    public void Configure(EntityTypeBuilder<TransactionLog> b)
    {
        b.ToTable("TransactionLogs");
        b.HasKey(x => x.Id);

        b.Property(x => x.FileName).HasMaxLength(255).IsRequired();
        b.Property(x => x.StoredFileName).HasMaxLength(255).IsRequired();
        b.Property(x => x.ContentType).HasMaxLength(100).IsRequired();
        b.Property(x => x.StoragePath).HasMaxLength(500).IsRequired();
        b.Property(x => x.BankName).HasMaxLength(100);
        b.Property(x => x.AccountNumberLast4).HasMaxLength(4);
        b.Property(x => x.ParseErrors).HasColumnType("nvarchar(max)");

        b.HasIndex(x => x.UserId);
        b.HasIndex(x => x.BorrowerId);

        b.HasMany(x => x.TransactionRecords)
            .WithOne(x => x.TransactionLog)
            .HasForeignKey(x => x.TransactionLogId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasOne(x => x.FinancialStatement)
            .WithOne(x => x.TransactionLog)
            .HasForeignKey<FinancialStatement>(x => x.TransactionLogId)
            .OnDelete(DeleteBehavior.Cascade);

        b.Property(x => x.RowVersion).IsRowVersion();
    }
}
