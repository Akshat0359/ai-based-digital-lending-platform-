using VelocityCredit.Domain.Entities.AI;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace VelocityCredit.Infrastructure.Persistence.Configurations.AI;

public class LoanRecommendationConfiguration : IEntityTypeConfiguration<LoanRecommendation>
{
    public void Configure(EntityTypeBuilder<LoanRecommendation> b)
    {
        b.ToTable("LoanRecommendations");
        b.HasKey(x => x.Id);

        b.Property(x => x.Recommendations).HasColumnType("nvarchar(max)");
        b.Property(x => x.ModelVersion).HasMaxLength(50);
        b.Property(x => x.ModelName).HasMaxLength(200);

        b.HasOne(x => x.Borrower).WithMany().HasForeignKey(x => x.BorrowerId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(x => x.BorrowerId);

        b.Property(x => x.RowVersion).IsRowVersion();
    }
}
