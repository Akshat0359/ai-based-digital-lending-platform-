using VelocityCredit.Domain.Entities.AI;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace VelocityCredit.Infrastructure.Persistence.Configurations.AI;

public class AnomalyAlertConfiguration : IEntityTypeConfiguration<AnomalyAlert>
{
    public void Configure(EntityTypeBuilder<AnomalyAlert> b)
    {
        b.ToTable("AnomalyAlerts");
        b.HasKey(x => x.Id);

        b.Property(x => x.Title).HasMaxLength(200);
        b.Property(x => x.Description).HasMaxLength(2000);
        b.Property(x => x.ShapExplanation).HasColumnType("nvarchar(max)");
        b.Property(x => x.ModelVersion).HasMaxLength(50);
        b.Property(x => x.DismissedByUserId).HasMaxLength(450);
        b.Property(x => x.DismissalReason).HasMaxLength(500);

        b.HasOne(x => x.Borrower).WithMany().HasForeignKey(x => x.BorrowerId)
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.TransactionRecord).WithMany().HasForeignKey(x => x.TransactionRecordId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(x => new { x.BorrowerId, x.Status });

        b.Property(x => x.RowVersion).IsRowVersion();
    }
}
