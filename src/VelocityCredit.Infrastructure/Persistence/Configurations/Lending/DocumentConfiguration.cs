using VelocityCredit.Domain.Entities.Lending;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace VelocityCredit.Infrastructure.Persistence.Configurations.Lending;

public class DocumentConfiguration : IEntityTypeConfiguration<Document>
{
    public void Configure(EntityTypeBuilder<Document> b)
    {
        b.ToTable("Documents");
        b.HasKey(x => x.Id);

        b.Property(x => x.FileName).HasMaxLength(500).IsRequired();
        b.Property(x => x.StoredFileName).HasMaxLength(500).IsRequired();
        b.Property(x => x.ContentType).HasMaxLength(100).IsRequired();
        b.Property(x => x.StoragePath).HasMaxLength(1000).IsRequired();
        b.Property(x => x.VerifiedBy).HasMaxLength(450);
        b.Property(x => x.RejectionReason).HasMaxLength(1000);
        b.Property(x => x.RazorpayDocumentId).HasMaxLength(64);

        // Indexes for owner-based lookups
        b.HasIndex(x => new { x.OwnerId, x.OwnerType });
        b.HasIndex(x => new { x.OwnerId, x.OwnerType, x.DocumentType });
        // Sparse uniqueness on Razorpay-mirrored documents (Phase 02 §14.4).
        b.HasIndex(x => x.RazorpayDocumentId)
            .IsUnique()
            .HasFilter("[RazorpayDocumentId] IS NOT NULL");

        b.Property(x => x.RowVersion).IsRowVersion();
    }
}
