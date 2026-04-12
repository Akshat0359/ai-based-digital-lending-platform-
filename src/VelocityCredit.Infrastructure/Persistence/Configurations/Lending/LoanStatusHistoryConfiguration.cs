using VelocityCredit.Domain.Entities.Lending;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace VelocityCredit.Infrastructure.Persistence.Configurations.Lending;

/// <summary>
/// Configuration for the append-only LoanStatusHistory audit log.
/// Does NOT apply soft-delete filters — these records are immutable.
/// </summary>
public class LoanStatusHistoryConfiguration : IEntityTypeConfiguration<LoanStatusHistory>
{
    public void Configure(EntityTypeBuilder<LoanStatusHistory> b)
    {
        b.ToTable("LoanStatusHistory");
        b.HasKey(x => x.Id);

        b.Property(x => x.ChangedBy).HasMaxLength(450).IsRequired();
        b.Property(x => x.Notes).HasMaxLength(1000);

        // Index for fast lookup by loan
        b.HasIndex(x => x.LoanId);

        // FK to Loan (cascade delete — history goes with the loan)
        b.HasOne(x => x.Loan)
            .WithMany(x => x.StatusHistory)
            .HasForeignKey(x => x.LoanId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
