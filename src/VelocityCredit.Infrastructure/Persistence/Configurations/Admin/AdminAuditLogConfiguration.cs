using VelocityCredit.Domain.Entities.Admin;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace VelocityCredit.Infrastructure.Persistence.Configurations.Admin;

public class AdminAuditLogConfiguration : IEntityTypeConfiguration<AdminAuditLog>
{
    public void Configure(EntityTypeBuilder<AdminAuditLog> b)
    {
        b.ToTable("AdminAuditLogs");
        b.HasKey(x => x.Id);

        b.Property(x => x.AdminUserName).HasMaxLength(200).IsRequired();
        b.Property(x => x.Action).HasConversion<int>();
        b.Property(x => x.TargetEntityType).HasMaxLength(100).IsRequired();
        b.Property(x => x.Reason).HasMaxLength(1000);
        b.Property(x => x.Notes).HasMaxLength(2000);
        b.Property(x => x.IpAddress).HasMaxLength(45);
        b.Property(x => x.UserAgent).HasMaxLength(500);
        b.Property(x => x.ErrorMessage).HasMaxLength(2000);
        b.Property(x => x.PreviousState).HasMaxLength(4000);
        b.Property(x => x.NewState).HasMaxLength(4000);

        // Indexes
        b.HasIndex(x => new { x.AdminUserId, x.CreatedAtUtc })
            .HasDatabaseName("IX_AdminAuditLog_AdminUserId_CreatedAtUtc");

        b.HasIndex(x => x.Action)
            .HasDatabaseName("IX_AdminAuditLog_Action");

        b.HasIndex(x => new { x.TargetEntityType, x.TargetEntityId })
            .HasDatabaseName("IX_AdminAuditLog_TargetEntityType_TargetEntityId");

        b.HasIndex(x => x.CorrelationId)
            .HasDatabaseName("IX_AdminAuditLog_CorrelationId");

        b.HasIndex(x => x.CreatedAtUtc)
            .HasDatabaseName("IX_AdminAuditLog_CreatedAtUtc");
    }
}
