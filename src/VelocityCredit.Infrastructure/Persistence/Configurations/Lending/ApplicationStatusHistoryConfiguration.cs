using VelocityCredit.Domain.Entities.Lending;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace VelocityCredit.Infrastructure.Persistence.Configurations.Lending;

/// <summary>
/// Configuration for the append-only ApplicationStatusHistory audit log.
/// Does NOT apply soft-delete filters — these records are immutable.
/// Uses AuditLogEntity base (no RowVersion, no soft-delete).
/// </summary>
public class ApplicationStatusHistoryConfiguration : IEntityTypeConfiguration<ApplicationStatusHistory>
{
    public void Configure(EntityTypeBuilder<ApplicationStatusHistory> b)
    {
        b.ToTable("ApplicationStatusHistory");
        b.HasKey(x => x.Id);

        b.Property(x => x.ChangedBy).HasMaxLength(450).IsRequired();
        b.Property(x => x.Notes).HasMaxLength(1000);

        // Index for fast lookup by application
        b.HasIndex(x => x.LoanApplicationId);

        // FK to LoanApplication (cascade delete — history goes with the application)
        b.HasOne(x => x.LoanApplication)
            .WithMany(x => x.StatusHistory)
            .HasForeignKey(x => x.LoanApplicationId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
