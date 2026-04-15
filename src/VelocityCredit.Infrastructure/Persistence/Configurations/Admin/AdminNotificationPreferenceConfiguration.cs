using VelocityCredit.Domain.Entities.Admin;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace VelocityCredit.Infrastructure.Persistence.Configurations.Admin;

public class AdminNotificationPreferenceConfiguration : IEntityTypeConfiguration<AdminNotificationPreference>
{
    public void Configure(EntityTypeBuilder<AdminNotificationPreference> b)
    {
        b.ToTable("AdminNotificationPreferences");
        b.HasKey(x => x.Id);

        // Unique index on admin user
        b.HasIndex(x => x.AdminUserId).IsUnique();

        // Precision for threshold percentages
        b.Property(x => x.NpaThresholdPercent).HasPrecision(5, 2);
        b.Property(x => x.ModelAccuracyThresholdPercent).HasPrecision(5, 2);

        // Enum stored as int
        b.Property(x => x.AlertChannel).HasConversion<int>();

        b.Property(x => x.RowVersion).IsRowVersion();
    }
}
