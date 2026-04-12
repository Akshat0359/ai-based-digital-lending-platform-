using VelocityCredit.Domain.Entities.Lending;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace VelocityCredit.Infrastructure.Persistence.Configurations.Lending;

public class LoanProductConfiguration : IEntityTypeConfiguration<LoanProduct>
{
    public void Configure(EntityTypeBuilder<LoanProduct> b)
    {
        b.ToTable("LoanProducts");
        b.HasKey(x => x.Id);

        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Code).HasMaxLength(50).IsRequired();
        b.Property(x => x.Description).HasMaxLength(2000).IsRequired();
        b.Property(x => x.EligibilityCriteria).HasMaxLength(2000);

        b.Property(x => x.InterestRatePerAnnum).HasPrecision(5, 2);
        b.Property(x => x.ProcessingFeePercent).HasPrecision(5, 2);
        b.Property(x => x.PrepaymentPenaltyPercent).HasPrecision(5, 2);
        b.Property(x => x.LatePenaltyRatePerAnnum).HasPrecision(5, 2);
        b.Property(x => x.MaxDebtToIncomeRatio).HasPrecision(5, 4);

        b.Property(x => x.MinAmount).HasPrecision(18, 2);
        b.Property(x => x.MaxAmount).HasPrecision(18, 2);
        b.Property(x => x.MinMonthlyIncome).HasPrecision(18, 2);

        // RequiredDocumentTypes stored as JSON string (not a separate table)
        b.Property(x => x.RequiredDocumentTypes)
            .HasColumnType("nvarchar(max)")
            .IsRequired();

        // Unique constraints
        b.HasIndex(x => x.Name).IsUnique();
        b.HasIndex(x => x.Code).IsUnique();

        // Index for active product filtering
        b.HasIndex(x => x.IsActive);

        b.Property(x => x.RowVersion).IsRowVersion();
    }
}
