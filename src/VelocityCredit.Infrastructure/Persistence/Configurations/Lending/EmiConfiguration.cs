using VelocityCredit.Domain.Entities.Lending;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace VelocityCredit.Infrastructure.Persistence.Configurations.Lending;

public class EmiConfiguration : IEntityTypeConfiguration<Emi>
{
    public void Configure(EntityTypeBuilder<Emi> b)
    {
        b.ToTable("Emis");
        b.HasKey(x => x.Id);

        b.Property(x => x.PaymentReferenceId).HasMaxLength(100);

        b.Property(x => x.TotalAmount).HasPrecision(18, 2);
        b.Property(x => x.PrincipalComponent).HasPrecision(18, 2);
        b.Property(x => x.InterestComponent).HasPrecision(18, 2);
        b.Property(x => x.RemainingBalance).HasPrecision(18, 2);
        b.Property(x => x.PaidAmount).HasPrecision(18, 2);
        b.Property(x => x.LateFee).HasPrecision(18, 2);

        // Composite unique index — one installment number per loan
        b.HasIndex(x => new { x.LoanId, x.InstallmentNumber }).IsUnique();

        // Index for overdue/due EMI queries (used by background job)
        b.HasIndex(x => new { x.DueDate, x.Status });

        // FK to Loan (cascade delete — EMIs go with the loan)
        b.HasOne(x => x.Loan)
            .WithMany(x => x.Emis)
            .HasForeignKey(x => x.LoanId)
            .OnDelete(DeleteBehavior.Cascade);

        b.Property(x => x.RowVersion).IsRowVersion();
    }
}
