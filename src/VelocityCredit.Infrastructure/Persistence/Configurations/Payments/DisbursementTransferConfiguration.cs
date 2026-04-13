using VelocityCredit.Domain.Entities.Payments;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace VelocityCredit.Infrastructure.Persistence.Configurations.Payments;

public class DisbursementTransferConfiguration : IEntityTypeConfiguration<DisbursementTransfer>
{
    public void Configure(EntityTypeBuilder<DisbursementTransfer> b)
    {
        b.ToTable("DisbursementTransfers");
        b.HasKey(x => x.Id);

        b.Property(x => x.RazorpayTransferId).HasMaxLength(100);
        b.Property(x => x.RazorpayPayoutId).HasMaxLength(100);
        b.Property(x => x.UtrNumber).HasMaxLength(50);
        b.Property(x => x.BeneficiaryName).HasMaxLength(200).IsRequired();
        b.Property(x => x.BeneficiaryAccountNumber).HasMaxLength(20).IsRequired();
        b.Property(x => x.BeneficiaryIfsc).HasMaxLength(11).IsRequired();
        b.Property(x => x.FailureReason).HasMaxLength(500);
        b.Property(x => x.InitiatedBy).HasMaxLength(100).IsRequired();

        b.Property(x => x.Amount).HasPrecision(18, 2);

        b.HasIndex(x => x.LoanId).IsUnique();

        b.Property(x => x.RowVersion).IsRowVersion();
    }
}
