using VelocityCredit.Domain.Entities.Lending;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace VelocityCredit.Infrastructure.Persistence.Configurations.Lending;

public class LoanConfiguration : IEntityTypeConfiguration<Loan>
{
    public void Configure(EntityTypeBuilder<Loan> b)
    {
        b.ToTable("Loans");
        b.HasKey(x => x.Id);

        b.Property(x => x.LoanNumber).HasMaxLength(25).IsRequired();
        b.Property(x => x.DisbursementTransactionId).HasMaxLength(200);

        // Money columns — all INR, precision(18,2)
        b.Property(x => x.PrincipalAmount).HasPrecision(18, 2);
        b.Property(x => x.InterestRatePerAnnum).HasPrecision(5, 2);
        b.Property(x => x.EmiAmount).HasPrecision(18, 2);
        b.Property(x => x.TotalInterest).HasPrecision(18, 2);
        b.Property(x => x.TotalPayable).HasPrecision(18, 2);
        b.Property(x => x.ProcessingFee).HasPrecision(18, 2);
        b.Property(x => x.DisbursedAmount).HasPrecision(18, 2);
        b.Property(x => x.OutstandingPrincipal).HasPrecision(18, 2);
        b.Property(x => x.OutstandingAmount).HasPrecision(18, 2);
        b.Property(x => x.ForeclosureAmount).HasPrecision(18, 2);
        b.Property(x => x.ForeclosurePenalty).HasPrecision(18, 2);
        b.Property(x => x.WrittenOffAmount).HasPrecision(18, 2);

        // Unique constraints
        b.HasIndex(x => x.LoanNumber).IsUnique();
        b.HasIndex(x => x.ApplicationId).IsUnique();

        // Composite index for borrower's loan list
        b.HasIndex(x => new { x.BorrowerId, x.Status });

        // FK to LoanApplication (restrict delete)
        b.HasOne(x => x.Application)
            .WithMany()
            .HasForeignKey(x => x.ApplicationId)
            .OnDelete(DeleteBehavior.Restrict);

        // EMIs (cascade delete — EMIs go with the loan)
        b.HasMany(x => x.Emis)
            .WithOne(x => x.Loan)
            .HasForeignKey(x => x.LoanId)
            .OnDelete(DeleteBehavior.Cascade);

        // Status history (cascade delete)
        b.HasMany(x => x.StatusHistory)
            .WithOne(x => x.Loan)
            .HasForeignKey(x => x.LoanId)
            .OnDelete(DeleteBehavior.Cascade);

        b.Property(x => x.RowVersion).IsRowVersion();
    }
}
