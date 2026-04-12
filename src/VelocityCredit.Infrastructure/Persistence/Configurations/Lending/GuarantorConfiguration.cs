using VelocityCredit.Domain.Entities.Lending;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace VelocityCredit.Infrastructure.Persistence.Configurations.Lending;

public class GuarantorConfiguration : IEntityTypeConfiguration<Guarantor>
{
    public void Configure(EntityTypeBuilder<Guarantor> b)
    {
        b.ToTable("Guarantors");
        b.HasKey(x => x.Id);

        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Relationship).HasMaxLength(100).IsRequired();
        b.Property(x => x.PhoneNumber).HasMaxLength(15).IsRequired();
        b.Property(x => x.Email).HasMaxLength(256);
        b.Property(x => x.PanNumber).HasMaxLength(10);
        b.Property(x => x.MonthlyIncome).HasPrecision(18, 2);

        // FK to LoanApplication (cascade delete)
        b.HasOne(x => x.LoanApplication)
            .WithMany(x => x.Guarantors)
            .HasForeignKey(x => x.LoanApplicationId)
            .OnDelete(DeleteBehavior.Cascade);

        // Optional FK to Document (no cascade — document can outlive guarantor)
        b.HasOne(x => x.Document)
            .WithMany()
            .HasForeignKey(x => x.DocumentId)
            .OnDelete(DeleteBehavior.SetNull)
            .IsRequired(false);

        b.Property(x => x.RowVersion).IsRowVersion();
    }
}
