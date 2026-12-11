using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vectarr.Palooza.Model;

namespace Vectarr.Palooza.Context.Configuration
{
    public class BuyerWebhookConfig : IEntityTypeConfiguration<BuyerWebhook>
    {
        public void Configure(EntityTypeBuilder<BuyerWebhook> builder)
        {
            builder.HasIndex(x => x.PublicId).IsUnique();
            builder.Property(x => x.Url).IsRequired().HasMaxLength(500);
            builder.Property(x => x.SigningSecret).IsRequired().HasMaxLength(80);
            builder.HasIndex(x => x.OwnerIdentityId);
        }
    }

    public class BuyerWebhookDeliveryConfig : IEntityTypeConfiguration<BuyerWebhookDelivery>
    {
        public void Configure(EntityTypeBuilder<BuyerWebhookDelivery> builder)
        {
            builder.Property(x => x.EventType).IsRequired().HasMaxLength(64);
            builder.Property(x => x.State).IsRequired().HasMaxLength(16);
            builder.Property(x => x.PayloadJson).IsRequired().HasColumnType("text");
            builder.Property(x => x.LastError).HasMaxLength(500);
            builder.HasIndex(x => new { x.State, x.NextAttemptAt });
            builder.HasOne(x => x.Webhook)
                .WithMany(x => x.Deliveries)
                .HasForeignKey(x => x.BuyerWebhookId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
