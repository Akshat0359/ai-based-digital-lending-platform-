using VelocityCredit.Domain.Entities.AI;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace VelocityCredit.Infrastructure.Persistence.Configurations.AI;

public class FinancialHealthAssessmentConfiguration
    : IEntityTypeConfiguration<FinancialHealthAssessment>
{
    public void Configure(EntityTypeBuilder<FinancialHealthAssessment> b)
    {
        b.ToTable("FinancialHealthAssessments");
        b.HasKey(x => x.Id);

        b.Property(x => x.DefaultProbability).HasPrecision(18, 6);
        b.Property(x => x.Recommendations).HasColumnType("nvarchar(max)");
        b.Property(x => x.TopRiskFactors).HasColumnType("nvarchar(max)");
        b.Property(x => x.ShapValues).HasColumnType("nvarchar(max)");
        b.Property(x => x.ThresholdsUsed).HasColumnType("nvarchar(max)");
        b.Property(x => x.ModelVersion).HasMaxLength(50);

        b.HasOne(x => x.Borrower).WithMany().HasForeignKey(x => x.BorrowerId)
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.FinancialStatement).WithMany().HasForeignKey(x => x.FinancialStatementId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(x => x.BorrowerId);

        b.Property(x => x.RowVersion).IsRowVersion();
    }
}
