using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VelocityCredit.Domain.Entities.Lending;

namespace VelocityCredit.Infrastructure.Persistence.Configurations.Lending;

/// <summary>
/// EF Core configuration for <see cref="BureauCheckHistory"/>. The entity
/// inherits from <c>BaseEntity</c> (soft-delete + RowVersion + audit
/// columns), but application handlers treat the table as append-only — only
/// <c>AddAsync</c> is ever invoked for it. One row is written per provider
/// call attempt (success or failure).
/// </summary>
public class BureauCheckHistoryConfiguration : IEntityTypeConfiguration<BureauCheckHistory>
{
    public void Configure(EntityTypeBuilder<BureauCheckHistory> b)
    {
        b.ToTable("BureauCheckHistory");
        b.HasKey(x => x.Id);

        b.Property(x => x.BorrowerId).IsRequired();
        b.Property(x => x.IsSuccess).IsRequired();
        b.Property(x => x.Score);
        b.Property(x => x.Source)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();
        b.Property(x => x.ProviderReference).HasMaxLength(100);
        b.Property(x => x.CheckedAtUtc)
            .HasColumnType("datetime2")
            .IsRequired();

        // TimeSpan -> ticks (bigint) round-trip. SQL Server's native `time`
        // type caps at 23:59:59.9999999 and overflows for multi-day validity
        // windows (CacheValidityDays defaults to 90), so persist as ticks.
        // Nullable so failure rows persist as NULL.
        b.Property(x => x.Validity)
            .HasConversion<long?>()
            .HasColumnType("bigint");

        // Raw payload captured for auditor review — unbounded, stored as nvarchar(max).
        b.Property(x => x.RawResponseJson)
            .HasColumnType("nvarchar(max)");

        b.Property(x => x.FailureReason)
            .HasConversion<string>()
            .HasMaxLength(64);

        b.Property(x => x.ErrorMessage).HasMaxLength(2000);

        // Audit lookups are ordered newest-first per borrower.
        b.HasIndex(x => new { x.BorrowerId, x.CheckedAtUtc })
            .IsDescending(false, true)
            .HasDatabaseName("IX_BureauCheckHistory_BorrowerId_CheckedAtUtc");

        // FK to Borrower: restrict delete — audit rows must outlive
        // borrower aggregate-level cleanup decisions (which go through
        // soft-delete anyway). Cascade would erase audit.
        b.HasOne<Borrower>()
            .WithMany()
            .HasForeignKey(x => x.BorrowerId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
