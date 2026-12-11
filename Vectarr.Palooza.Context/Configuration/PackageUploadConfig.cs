using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vectarr.Palooza.Model;

namespace Vectarr.Palooza.Context.Configuration
{
    public class PackageUploadConfig : IEntityTypeConfiguration<PackageUpload>
    {
        public void Configure(EntityTypeBuilder<PackageUpload> builder)
        {
            builder.HasIndex(x => x.PublicId).IsUnique();
            builder.Property(x => x.Status).IsRequired().HasMaxLength(32);
            builder.Property(x => x.Outcome).IsRequired().HasMaxLength(32);
            builder.Property(x => x.ClientReference).HasMaxLength(120);
            builder.Property(x => x.IdempotencyKey).HasMaxLength(200);
            builder.Property(x => x.ReportJson).HasColumnType("text");
            builder.Property(x => x.LotPublicIds).HasColumnType("text");
            builder.Property(x => x.PublishedBy).HasMaxLength(16);
            builder.HasIndex(x => new { x.OwnerIdentityId, x.IdempotencyKey })
                .IsUnique()
                .HasFilter("\"IdempotencyKey\" IS NOT NULL AND \"IsRemoved\" = false");
        }
    }

    public class PackageUploadAlertConfig : IEntityTypeConfiguration<PackageUploadAlert>
    {
        public void Configure(EntityTypeBuilder<PackageUploadAlert> builder)
        {
            builder.HasIndex(x => x.PublicId).IsUnique();
            builder.Property(x => x.Outcome).IsRequired().HasMaxLength(32);
            builder.Property(x => x.Summary).IsRequired().HasMaxLength(500);
            builder.Property(x => x.Status).IsRequired().HasMaxLength(32);
            builder.HasIndex(x => new { x.Status, x.CreatedDate });
            builder.HasOne(x => x.PackageUpload)
                .WithMany()
                .HasForeignKey(x => x.PackageUploadId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
