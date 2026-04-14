using VelocityCredit.Domain.Entities.AI;
using VelocityCredit.Domain.Entities.Lending;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace VelocityCredit.Infrastructure.Persistence.Configurations.AI;

public class CreditAssessmentConfiguration : IEntityTypeConfiguration<CreditAssessment>
{
    public void Configure(EntityTypeBuilder<CreditAssessment> b)
    {
        b.ToTable("CreditAssessments");
        b.HasKey(x => x.Id);

        b.Property(x => x.RequestedAmount).HasPrecision(18, 2);
        b.Property(x => x.ProposedEmi).HasPrecision(18, 2);
        b.Property(x => x.DefaultProbability).HasPrecision(18, 6);
        b.Property(x => x.ApprovalProbability).HasPrecision(18, 6);

        b.Property(x => x.RiskFactors).HasColumnType("nvarchar(max)");
        b.Property(x => x.ImprovementSuggestions).HasColumnType("nvarchar(max)");
        b.Property(x => x.FeatureImportance).HasColumnType("nvarchar(max)");

        b.Property(x => x.ModelVersion).HasMaxLength(50);
        b.Property(x => x.ModelName).HasMaxLength(200);
        b.Property(x => x.OverrideReason).HasMaxLength(1000);

        b.HasOne(x => x.Borrower).WithMany().HasForeignKey(x => x.BorrowerId)
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.LoanApplication).WithMany().HasForeignKey(x => x.LoanApplicationId)
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.LoanProduct).WithMany().HasForeignKey(x => x.LoanProductId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(x => x.BorrowerId);
        b.HasIndex(x => x.LoanApplicationId);

        b.Property(x => x.RowVersion).IsRowVersion();
    }
}
