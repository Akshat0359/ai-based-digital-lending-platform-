using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VelocityCredit.Domain.Entities.Lending;

namespace VelocityCredit.Infrastructure.Persistence.Configurations.Lending;

/// <summary>
/// EF Core configuration for <see cref="BureauCheckHistory"/>. Append-only
/// audit table — no soft-delete, no RowVersion, no update path. One row per
/// provider call attempt (success or failure).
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

        // TimeSpan -> ticks round-trip. Nullable so failure rows persist as NULL.
        b.Property(x => x.Validity);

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
