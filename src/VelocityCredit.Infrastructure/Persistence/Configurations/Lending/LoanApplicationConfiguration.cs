using VelocityCredit.Domain.Entities.Lending;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace VelocityCredit.Infrastructure.Persistence.Configurations.Lending;

public class LoanApplicationConfiguration : IEntityTypeConfiguration<LoanApplication>
{
    public void Configure(EntityTypeBuilder<LoanApplication> b)
    {
        b.ToTable("LoanApplications");
        b.HasKey(x => x.Id);

        b.Property(x => x.ApplicationNumber).HasMaxLength(20).IsRequired();
        b.Property(x => x.Purpose).HasMaxLength(1000).IsRequired();
        b.Property(x => x.ReviewNotes).HasMaxLength(2000);
        b.Property(x => x.ApprovalConditions).HasMaxLength(2000);
        b.Property(x => x.RejectionReason).HasMaxLength(2000);
        b.Property(x => x.CancellationReason).HasMaxLength(1000);
        b.Property(x => x.ReviewedBy).HasMaxLength(450);

        b.Property(x => x.RequestedAmount).HasPrecision(18, 2);
        b.Property(x => x.ApprovedAmount).HasPrecision(18, 2);

        // JSON blobs — stored as nvarchar(max), not validated until submit
        b.Property(x => x.PersonalInfoJson).HasColumnType("nvarchar(max)");
        b.Property(x => x.FinancialInfoJson).HasColumnType("nvarchar(max)");

        // Unique constraint on ApplicationNumber
        b.HasIndex(x => x.ApplicationNumber).IsUnique();

        // Composite index for borrower's application list
        b.HasIndex(x => new { x.BorrowerId, x.Status });
        b.HasIndex(x => x.Status);

        // FK to Borrower (restrict delete)
        b.HasOne(x => x.Borrower)
            .WithMany()
            .HasForeignKey(x => x.BorrowerId)
            .OnDelete(DeleteBehavior.Restrict);

        // FK to LoanProduct (restrict delete)
        b.HasOne(x => x.LoanProduct)
            .WithMany()
            .HasForeignKey(x => x.LoanProductId)
            .OnDelete(DeleteBehavior.Restrict);

        // Status history (cascade delete — history goes with the application)
        b.HasMany(x => x.StatusHistory)
            .WithOne(x => x.LoanApplication)
            .HasForeignKey(x => x.LoanApplicationId)
            .OnDelete(DeleteBehavior.Cascade);

        // Guarantors (cascade delete)
        b.HasMany(x => x.Guarantors)
            .WithOne(x => x.LoanApplication)
            .HasForeignKey(x => x.LoanApplicationId)
            .OnDelete(DeleteBehavior.Cascade);

        b.Property(x => x.RowVersion).IsRowVersion();
    }
}
