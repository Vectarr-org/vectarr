using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vectarr.Palooza.Model;

namespace Vectarr.Palooza.Context.Configuration
{
    public class BidLotConfig : IEntityTypeConfiguration<BidLot>
    {
        public void Configure(EntityTypeBuilder<BidLot> builder)
        {
            builder.Property(x => x.ReferenceNumber).IsRequired().HasMaxLength(32);
            builder.HasIndex(x => x.ReferenceNumber).IsUnique();
            builder.HasIndex(x => x.PublicId).IsUnique();
            builder.Property(x => x.Name).IsRequired().HasMaxLength(200);
            builder.Property(x => x.Status).IsRequired().HasMaxLength(32);
            builder.Property(x => x.ClientReference).HasMaxLength(120);
            builder.Property(x => x.Kind).HasMaxLength(80);
            builder.Property(x => x.Process).HasMaxLength(120);
            builder.Property(x => x.Folder).HasMaxLength(300);
            builder.Property(x => x.City).HasMaxLength(80);
            builder.Property(x => x.State).HasMaxLength(80);
            builder.Property(x => x.PostalCode).HasMaxLength(20);
            builder.Property(x => x.Country).HasMaxLength(56);
            builder.Property(x => x.ManifestHash).HasMaxLength(64);
            builder.Property(x => x.PublishedAt);
            builder.Property(x => x.BidDeadlineUtc);
            builder.Property(x => x.DeadlineNotifiedAt);
            builder.Property(x => x.Notes).HasColumnType("text");
            builder.HasIndex(x => new { x.OwnerIdentityId, x.ClientReference })
                .IsUnique()
                .HasFilter("\"ClientReference\" IS NOT NULL AND \"IsRemoved\" = false");
            builder.HasOne(x => x.Owner)
                .WithMany()
                .HasForeignKey(x => x.OwnerIdentityId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }

    public class BidLotPartConfig : IEntityTypeConfiguration<BidLotPart>
    {
        public void Configure(EntityTypeBuilder<BidLotPart> builder)
        {
            builder.HasIndex(x => x.PublicId).IsUnique();
            builder.Property(x => x.PartNumber).IsRequired().HasMaxLength(80);
            builder.Property(x => x.PartName).HasMaxLength(200);
            builder.Property(x => x.Description).HasMaxLength(2000);
            builder.Property(x => x.Material).HasMaxLength(500);
            builder.Property(x => x.Process).HasMaxLength(120);
            builder.Property(x => x.ProcessDetail).HasMaxLength(500);
            builder.Property(x => x.ThicknessMm).HasMaxLength(80);
            builder.Property(x => x.SizeMm).HasMaxLength(120);
            builder.Property(x => x.Hands).HasMaxLength(200);
            builder.Property(x => x.FinishCode).HasMaxLength(80);
            builder.Property(x => x.FinishText).HasMaxLength(500);
            builder.Property(x => x.FinishLotId).HasMaxLength(80);
            builder.Property(x => x.Status).IsRequired().HasMaxLength(32);
            builder.Property(x => x.ClientReference).HasMaxLength(120);
            builder.Property(x => x.City).HasMaxLength(80);
            builder.Property(x => x.State).HasMaxLength(80);
            builder.Property(x => x.PostalCode).HasMaxLength(20);
            builder.Property(x => x.Country).HasMaxLength(56);
            builder.Property(x => x.Requirements).HasColumnType("text");
            builder.Property(x => x.Notes).HasColumnType("text");
            builder.HasIndex(x => new { x.BidLotId, x.ClientReference })
                .IsUnique()
                .HasFilter("\"ClientReference\" IS NOT NULL AND \"IsRemoved\" = false");
            builder.HasOne(x => x.BidLot)
                .WithMany(x => x.Parts)
                .HasForeignKey(x => x.BidLotId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }

    public class BidLotFileConfig : IEntityTypeConfiguration<BidLotFile>
    {
        public void Configure(EntityTypeBuilder<BidLotFile> builder)
        {
            builder.HasIndex(x => x.PublicId).IsUnique();
            builder.Property(x => x.FileName).IsRequired().HasMaxLength(300);
            builder.Property(x => x.StoredFileName).IsRequired().HasMaxLength(80);
            builder.Property(x => x.ContentType).HasMaxLength(120);
            builder.HasOne(x => x.BidLot)
                .WithMany(x => x.ReferenceFiles)
                .HasForeignKey(x => x.BidLotId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(x => x.BidLotPart)
                .WithMany(x => x.Files)
                .HasForeignKey(x => x.BidLotPartId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }

    public class BidLotReceivedBidConfig : IEntityTypeConfiguration<BidLotReceivedBid>
    {
        public void Configure(EntityTypeBuilder<BidLotReceivedBid> builder)
        {
            builder.HasIndex(x => x.PublicId).IsUnique();
            builder.Property(x => x.Status).IsRequired().HasMaxLength(32);
            builder.Property(x => x.Currency).HasMaxLength(8);
            builder.Property(x => x.Amount).HasPrecision(12, 2);
            builder.Property(x => x.UnitCost).HasPrecision(12, 2);
            builder.Property(x => x.MarkupPercent).HasPrecision(6, 2);
            builder.Property(x => x.Notes).HasColumnType("text");
            builder.Property(x => x.DeclineReason).HasColumnType("text");
            builder.Property(x => x.SupplierName).HasMaxLength(200);
            builder.Property(x => x.InternalNotes).HasColumnType("text");
            builder.HasOne(x => x.BidLotPart)
                .WithMany(x => x.Bids)
                .HasForeignKey(x => x.BidLotPartId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }

    public class BuyerApiKeyConfig : IEntityTypeConfiguration<BuyerApiKey>
    {
        public void Configure(EntityTypeBuilder<BuyerApiKey> builder)
        {
            builder.HasIndex(x => x.PublicId).IsUnique();
            builder.HasIndex(x => x.KeyHash).IsUnique();
            builder.Property(x => x.Name).IsRequired().HasMaxLength(80);
            builder.Property(x => x.KeyPrefix).IsRequired().HasMaxLength(16);
            builder.Property(x => x.KeyHash).IsRequired().HasMaxLength(64);
            builder.HasOne(x => x.Owner)
                .WithMany()
                .HasForeignKey(x => x.OwnerIdentityId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }

    public class ApiIdempotencyRecordConfig : IEntityTypeConfiguration<ApiIdempotencyRecord>
    {
        public void Configure(EntityTypeBuilder<ApiIdempotencyRecord> builder)
        {
            builder.Property(x => x.Key).IsRequired().HasMaxLength(200);
            builder.Property(x => x.Route).IsRequired().HasMaxLength(80);
            builder.Property(x => x.RequestHash).IsRequired().HasMaxLength(64);
            builder.Property(x => x.LotPublicIds).IsRequired().HasColumnType("text");
            builder.HasIndex(x => new { x.OwnerIdentityId, x.Route, x.Key }).IsUnique();
        }
    }
}
