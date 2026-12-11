using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vectarr.Palooza.Model;

namespace Vectarr.Palooza.Context.Configuration
{
    public class BidLotPartQuestionConfig : IEntityTypeConfiguration<BidLotPartQuestion>
    {
        public void Configure(EntityTypeBuilder<BidLotPartQuestion> builder)
        {
            builder.HasIndex(x => x.PublicId).IsUnique();
            builder.Property(x => x.AuthorLabel).IsRequired().HasMaxLength(32);
            builder.Property(x => x.Body).IsRequired().HasMaxLength(2000);
            builder.HasIndex(x => new { x.BidLotPartId, x.AskerIdentityId });
            builder.HasOne(x => x.Part)
                .WithMany()
                .HasForeignKey(x => x.BidLotPartId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }

    public class BidLotPartAnswerConfig : IEntityTypeConfiguration<BidLotPartAnswer>
    {
        public void Configure(EntityTypeBuilder<BidLotPartAnswer> builder)
        {
            builder.HasIndex(x => x.PublicId).IsUnique();
            builder.Property(x => x.Body).IsRequired().HasMaxLength(2000);
            builder.HasOne(x => x.Question)
                .WithOne(x => x.Answer)
                .HasForeignKey<BidLotPartAnswer>(x => x.QuestionId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }

    public class BidLotPartEventConfig : IEntityTypeConfiguration<BidLotPartEvent>
    {
        public void Configure(EntityTypeBuilder<BidLotPartEvent> builder)
        {
            builder.HasIndex(x => x.PublicId).IsUnique();
            builder.Property(x => x.EventType).IsRequired().HasMaxLength(40);
            builder.Property(x => x.ActorLabel).HasMaxLength(32);
            builder.Property(x => x.Body).HasMaxLength(2000);
            builder.Property(x => x.PriorBody).HasMaxLength(2000);
            builder.HasIndex(x => new { x.BidLotPartId, x.OccurredAt });
            builder.HasOne(x => x.Part)
                .WithMany()
                .HasForeignKey(x => x.BidLotPartId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
