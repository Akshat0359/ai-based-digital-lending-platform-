using VelocityCredit.Domain.Entities.Identity;
using VelocityCredit.Domain.Entities.Lending;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace VelocityCredit.Infrastructure.Persistence.Configurations.Lending;

public class BorrowerConfiguration : IEntityTypeConfiguration<Borrower>
{
    public void Configure(EntityTypeBuilder<Borrower> b)
    {
        b.ToTable("Borrowers");
        b.HasKey(x => x.Id);

        b.Property(x => x.UserId).IsRequired();
        b.Property(x => x.FirstName).HasMaxLength(100).IsRequired();
        b.Property(x => x.LastName).HasMaxLength(100).IsRequired();
        b.Property(x => x.DateOfBirth).IsRequired();
        b.Property(x => x.Gender).IsRequired();

        b.Property(x => x.PanNumber).HasMaxLength(10).IsRequired();
        b.Property(x => x.AadhaarNumberHash).HasMaxLength(128).IsRequired();
        b.Property(x => x.AadhaarLastFourDigits).HasMaxLength(4).IsRequired();

        b.Property(x => x.PhoneNumber).HasMaxLength(15).IsRequired();
        b.Property(x => x.Email).HasMaxLength(256).IsRequired();

        b.Property(x => x.AddressLine1).HasMaxLength(500).IsRequired();
        b.Property(x => x.AddressLine2).HasMaxLength(500);
        b.Property(x => x.City).HasMaxLength(100).IsRequired();
        b.Property(x => x.State).HasMaxLength(100).IsRequired();
        b.Property(x => x.PinCode).HasMaxLength(6).IsRequired();

        b.Property(x => x.EmployerName).HasMaxLength(200);
        b.Property(x => x.MonthlyIncome).HasPrecision(18, 2);
        b.Property(x => x.ExistingEmiAmount).HasPrecision(18, 2);

        b.Property(x => x.KycRejectionReason).HasMaxLength(1000);
        b.Property(x => x.KycVerifiedBy).HasMaxLength(450);

        // Bureau-score provenance — kept as a string enum conversion so
        // future source values can be added without re-migrating the column.
        b.Property(x => x.CibilScoreSource)
            .HasConversion<string>()
            .HasMaxLength(32);
        b.Property(x => x.CibilScoreCheckedAtUtc)
            .HasColumnType("datetime2");
        b.Property(x => x.CibilScoreExpiresAtUtc)
            .HasColumnType("datetime2");
        b.Property(x => x.CibilScoreProviderReference)
            .HasMaxLength(100);

        // Unique constraints
        b.HasIndex(x => x.UserId).IsUnique();
        b.HasIndex(x => x.PanNumber).IsUnique();

        // FK to ApplicationUser (restrict delete — don't cascade delete borrower when user is deleted)
        b.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        b.Property(x => x.RowVersion).IsRowVersion();
    }
}
