using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vectarr.Palooza.Model;

namespace Vectarr.Palooza.Context.Configuration
{
    public class BuyerProjectConfig : IEntityTypeConfiguration<BuyerProject>
    {
        public void Configure(EntityTypeBuilder<BuyerProject> builder)
        {
            builder.Property(x => x.ReferenceNumber).IsRequired().HasMaxLength(32);
            builder.HasIndex(x => x.ReferenceNumber).IsUnique();
            builder.HasIndex(x => x.PublicId).IsUnique();
            builder.Property(x => x.Name).IsRequired().HasMaxLength(200);
            builder.Property(x => x.Status).IsRequired().HasMaxLength(32);
            builder.Property(x => x.Currency).IsRequired().HasMaxLength(8);
            builder.Property(x => x.ClientReference).HasMaxLength(120);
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

    public class BuyerProjectLotConfig : IEntityTypeConfiguration<BuyerProjectLot>
    {
        public void Configure(EntityTypeBuilder<BuyerProjectLot> builder)
        {
            builder.HasIndex(x => x.BidLotId).IsUnique().HasFilter("\"IsRemoved\" = false");
            builder.HasOne(x => x.BuyerProject)
                .WithMany(x => x.Lots)
                .HasForeignKey(x => x.BuyerProjectId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(x => x.BidLot)
                .WithMany()
                .HasForeignKey(x => x.BidLotId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }

    public class BuyerProjectPackageConfig : IEntityTypeConfiguration<BuyerProjectPackage>
    {
        public void Configure(EntityTypeBuilder<BuyerProjectPackage> builder)
        {
            builder.HasIndex(x => x.PublicId).IsUnique();
            builder.Property(x => x.Name).IsRequired().HasMaxLength(200);
            builder.Property(x => x.Kind).IsRequired().HasMaxLength(16);
            builder.HasOne(x => x.BuyerProject)
                .WithMany(x => x.Packages)
                .HasForeignKey(x => x.BuyerProjectId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }

    public class BuyerProjectPackageLotConfig : IEntityTypeConfiguration<BuyerProjectPackageLot>
    {
        public void Configure(EntityTypeBuilder<BuyerProjectPackageLot> builder)
        {
            builder.HasIndex(x => new { x.BuyerProjectPackageId, x.BidLotId }).IsUnique();
            builder.HasOne(x => x.Package)
                .WithMany(x => x.PackageLots)
                .HasForeignKey(x => x.BuyerProjectPackageId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(x => x.BidLot)
                .WithMany()
                .HasForeignKey(x => x.BidLotId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }

    public class BuyerProjectBidConfig : IEntityTypeConfiguration<BuyerProjectBid>
    {
        public void Configure(EntityTypeBuilder<BuyerProjectBid> builder)
        {
            builder.HasIndex(x => x.PublicId).IsUnique();
            builder.Property(x => x.Scope).IsRequired().HasMaxLength(16);
            builder.Property(x => x.Status).IsRequired().HasMaxLength(32);
            builder.Property(x => x.Currency).IsRequired().HasMaxLength(8);
            builder.Property(x => x.Amount).HasPrecision(12, 2);
            builder.Property(x => x.BuyerAmount).HasPrecision(12, 2);
            builder.Property(x => x.MarkupPercent).HasPrecision(6, 2);
            builder.Property(x => x.EstimatedShipping).HasPrecision(12, 2);
            builder.Property(x => x.Notes).HasColumnType("text");
            builder.Property(x => x.DeclineReason).HasColumnType("text");
            builder.HasIndex(x => new { x.BuyerProjectId, x.Status });
            builder.HasOne(x => x.BuyerProject)
                .WithMany(x => x.Bids)
                .HasForeignKey(x => x.BuyerProjectId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(x => x.Workshop)
                .WithMany()
                .HasForeignKey(x => x.WorkshopId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.HasOne(x => x.BidLot)
                .WithMany()
                .HasForeignKey(x => x.BidLotId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.HasOne(x => x.Package)
                .WithMany()
                .HasForeignKey(x => x.BuyerProjectPackageId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }

    public class BuyerProjectBidPartConfig : IEntityTypeConfiguration<BuyerProjectBidPart>
    {
        public void Configure(EntityTypeBuilder<BuyerProjectBidPart> builder)
        {
            builder.HasIndex(x => new { x.BuyerProjectBidId, x.BidLotPartId }).IsUnique();
            builder.HasOne(x => x.Bid)
                .WithMany(x => x.CoveredParts)
                .HasForeignKey(x => x.BuyerProjectBidId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(x => x.BidLotPart)
                .WithMany()
                .HasForeignKey(x => x.BidLotPartId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }

    public class BuyerProjectBidLotAmountConfig : IEntityTypeConfiguration<BuyerProjectBidLotAmount>
    {
        public void Configure(EntityTypeBuilder<BuyerProjectBidLotAmount> builder)
        {
            builder.Property(x => x.Amount).HasPrecision(12, 2);
            builder.Property(x => x.BuyerAmount).HasPrecision(12, 2);
            builder.HasIndex(x => new { x.BuyerProjectBidId, x.BidLotId }).IsUnique();
            builder.HasOne(x => x.Bid)
                .WithMany(x => x.LotAmounts)
                .HasForeignKey(x => x.BuyerProjectBidId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(x => x.BidLot)
                .WithMany()
                .HasForeignKey(x => x.BidLotId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }

    public class BuyerProjectAwardConfig : IEntityTypeConfiguration<BuyerProjectAward>
    {
        public void Configure(EntityTypeBuilder<BuyerProjectAward> builder)
        {
            builder.HasIndex(x => x.PublicId).IsUnique();
            builder.HasIndex(x => x.BuyerProjectBidId).IsUnique();
            builder.HasOne(x => x.BuyerProject)
                .WithMany(x => x.Awards)
                .HasForeignKey(x => x.BuyerProjectId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(x => x.Bid)
                .WithMany()
                .HasForeignKey(x => x.BuyerProjectBidId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }

    public class BuyerProjectPartStateConfig : IEntityTypeConfiguration<BuyerProjectPartState>
    {
        public void Configure(EntityTypeBuilder<BuyerProjectPartState> builder)
        {
            builder.Property(x => x.ProgressStatus).HasMaxLength(32);
            builder.Property(x => x.CustomerStatus).HasMaxLength(32);
            builder.HasIndex(x => x.BidLotPartId).IsUnique().HasFilter("\"IsRemoved\" = false");
            builder.HasOne(x => x.BuyerProject)
                .WithMany(x => x.PartStates)
                .HasForeignKey(x => x.BuyerProjectId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(x => x.BidLotPart)
                .WithMany()
                .HasForeignKey(x => x.BidLotPartId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }

    public class BuyerProjectPartEventConfig : IEntityTypeConfiguration<BuyerProjectPartEvent>
    {
        public void Configure(EntityTypeBuilder<BuyerProjectPartEvent> builder)
        {
            builder.Property(x => x.Status).IsRequired().HasMaxLength(32);
            builder.HasIndex(x => new { x.BuyerProjectId, x.BidLotPartId, x.At });
            builder.HasOne(x => x.BuyerProject)
                .WithMany(x => x.PartEvents)
                .HasForeignKey(x => x.BuyerProjectId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(x => x.BidLotPart)
                .WithMany()
                .HasForeignKey(x => x.BidLotPartId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }

    public class BuyerProjectOrderConfig : IEntityTypeConfiguration<BuyerProjectOrder>
    {
        public void Configure(EntityTypeBuilder<BuyerProjectOrder> builder)
        {
            builder.HasIndex(x => x.PublicId).IsUnique();
            builder.Property(x => x.Status).IsRequired().HasMaxLength(32);
            builder.Property(x => x.PaymentStatus).IsRequired().HasMaxLength(32);
            builder.Property(x => x.PaymentMethod).HasMaxLength(40);
            builder.Property(x => x.PaymentReference).HasMaxLength(120);
            builder.Property(x => x.PaymentAmount).HasPrecision(12, 2);
            builder.Property(x => x.AmountDue).HasPrecision(12, 2);
            builder.Property(x => x.StripeInvoiceId).HasMaxLength(80);
            builder.Property(x => x.StripeInvoiceStatus).HasMaxLength(32);
            builder.Property(x => x.HostedInvoiceUrl).HasMaxLength(500);
            builder.Property(x => x.PaymentFailureNote).HasColumnType("text");
            builder.Property(x => x.ChargeStatus).IsRequired().HasMaxLength(32);
            builder.Property(x => x.ChargeMessage).HasColumnType("text");
            builder.Property(x => x.Currency).IsRequired().HasMaxLength(8);
            builder.Property(x => x.Total).HasPrecision(12, 2);
            builder.HasOne(x => x.BuyerProject)
                .WithMany(x => x.Orders)
                .HasForeignKey(x => x.BuyerProjectId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }

    public class BuyerProjectOrderLineConfig : IEntityTypeConfiguration<BuyerProjectOrderLine>
    {
        public void Configure(EntityTypeBuilder<BuyerProjectOrderLine> builder)
        {
            builder.Property(x => x.Scope).IsRequired().HasMaxLength(16);
            builder.Property(x => x.SupplierLabel).IsRequired().HasMaxLength(32);
            builder.Property(x => x.SupplierName).HasMaxLength(200);
            builder.Property(x => x.SupplierCity).HasMaxLength(80);
            builder.Property(x => x.SupplierState).HasMaxLength(80);
            builder.Property(x => x.ShopAmount).HasPrecision(12, 2);
            builder.Property(x => x.MarkupPercent).HasPrecision(6, 2);
            builder.Property(x => x.BuyerAmount).HasPrecision(12, 2);
            builder.Property(x => x.Amount).HasPrecision(12, 2);
            builder.Property(x => x.EstimatedShipping).HasPrecision(12, 2);
            builder.HasOne(x => x.Order)
                .WithMany(x => x.Lines)
                .HasForeignKey(x => x.BuyerProjectOrderId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }

    public class BuyerProjectOrderLinePartConfig : IEntityTypeConfiguration<BuyerProjectOrderLinePart>
    {
        public void Configure(EntityTypeBuilder<BuyerProjectOrderLinePart> builder)
        {
            builder.Property(x => x.PartNumber).IsRequired().HasMaxLength(80);
            builder.HasOne(x => x.Line)
                .WithMany(x => x.Parts)
                .HasForeignKey(x => x.BuyerProjectOrderLineId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }

    public class ProcessedStripeEventConfig : IEntityTypeConfiguration<ProcessedStripeEvent>
    {
        public void Configure(EntityTypeBuilder<ProcessedStripeEvent> builder)
        {
            builder.HasIndex(x => x.EventId).IsUnique();
            builder.Property(x => x.EventId).IsRequired().HasMaxLength(80);
            builder.Property(x => x.EventType).IsRequired().HasMaxLength(80);
        }
    }
}
