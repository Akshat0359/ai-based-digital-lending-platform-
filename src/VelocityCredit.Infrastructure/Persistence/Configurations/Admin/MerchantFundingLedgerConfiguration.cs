using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VelocityCredit.Domain.Entities.Admin;

namespace VelocityCredit.Infrastructure.Persistence.Configurations.Admin;

/// <summary>
/// EF Core mapping for <see cref="MerchantFundingLedger"/> — the append-only
/// merchant balance ledger driving WS-8 funding pre-checks. Phase 02 §17.1.
/// </summary>
public class MerchantFundingLedgerConfiguration : IEntityTypeConfiguration<MerchantFundingLedger>
{
    public void Configure(EntityTypeBuilder<MerchantFundingLedger> b)
    {
        b.ToTable("MerchantFundingLedger");
        b.HasKey(x => x.Id);

        b.Property(x => x.OccurredAt).IsRequired();

        b.Property(x => x.Direction)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);

        b.Property(x => x.Amount).HasPrecision(18, 2).IsRequired();
        b.Property(x => x.SignedAmount).HasPrecision(18, 2).IsRequired();
        b.Property(x => x.BalanceAfter).HasPrecision(18, 2);

        b.Property(x => x.Currency)
            .IsRequired()
            .HasMaxLength(3);

        b.Property(x => x.Source)
            .IsRequired()
            .HasMaxLength(64);

        b.Property(x => x.ReferenceId).HasMaxLength(100);
        b.Property(x => x.Notes).HasMaxLength(1000);

        // Funding ledger time-series — primary access pattern is by date range,
        // optionally filtered by direction (top-up vs disbursement vs adjustment).
        b.HasIndex(x => new { x.OccurredAt, x.Direction })
            .HasDatabaseName("IX_MerchantFundingLedger_OccurredAt_Direction");

        // Optional dedupe: keeping (Source, ReferenceId) unique when ref is set
        // protects against duplicate disbursement-ledger rows from webhook
        // redeliveries in the rare race where the unique-key on Refund/Transfer
        // does not catch them first.
        b.HasIndex(x => new { x.Source, x.ReferenceId })
            .IsUnique()
            .HasFilter("[ReferenceId] IS NOT NULL")
            .HasDatabaseName("IX_MerchantFundingLedger_Source_ReferenceId");

        b.Property(x => x.RowVersion).IsRowVersion();

        // Append-only — no soft-delete semantics needed for the ledger.
    }
}
