using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vectarr.Palooza.Model;

namespace Vectarr.Palooza.Context.Configuration
{
    public class ContactFlagConfig : IEntityTypeConfiguration<ContactFlag>
    {
        public void Configure(EntityTypeBuilder<ContactFlag> builder)
        {
            builder.HasIndex(x => x.PublicId).IsUnique();
            builder.Property(x => x.ContentType).IsRequired().HasMaxLength(40);
            builder.Property(x => x.ContentId).IsRequired().HasMaxLength(64);
            builder.Property(x => x.PatternsJson).IsRequired();
            builder.Property(x => x.Snippet).IsRequired().HasMaxLength(200);
            builder.Property(x => x.FullText).IsRequired();
            builder.Property(x => x.Status).IsRequired().HasMaxLength(20);
            builder.HasIndex(x => new { x.Status, x.ContentType, x.AuthorIdentityId });
        }
    }

    public class ModerationAuditConfig : IEntityTypeConfiguration<ModerationAudit>
    {
        public void Configure(EntityTypeBuilder<ModerationAudit> builder)
        {
            builder.Property(x => x.Action).IsRequired().HasMaxLength(40);
            builder.Property(x => x.TargetType).HasMaxLength(40);
            builder.Property(x => x.TargetId).HasMaxLength(64);
            builder.Property(x => x.Reason).IsRequired().HasMaxLength(500);
            builder.HasIndex(x => x.CreatedDate);
        }
    }

    public class AccountBanConfig : IEntityTypeConfiguration<AccountBan>
    {
        public void Configure(EntityTypeBuilder<AccountBan> builder)
        {
            builder.HasIndex(x => x.IdentityId);
            builder.Property(x => x.Reason).IsRequired().HasMaxLength(500);
        }
    }
}
