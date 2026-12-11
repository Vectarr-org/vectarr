using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vectarr.Palooza.CoreClasses.Enums;
using Vectarr.Palooza.Model;

namespace Vectarr.Palooza.Context.Configuration
{
    public class ProjectConfig : IEntityTypeConfiguration<Project>
    {
        public void Configure(EntityTypeBuilder<Project> builder)
        {
            CustomerProjectKeys.Configure(builder);
            builder.Property(p => p.Name).IsRequired().HasMaxLength(200);
            builder.Property(p => p.CustomerDisplayName).HasMaxLength(200);
            builder.Property(p => p.Notes).HasColumnType("text");
            builder.Property(p => p.DefaultMarkupPercent).HasPrecision(9, 4).HasDefaultValue(30m);
            builder.Property(p => p.UsdToInrRate).HasPrecision(18, 6);
            builder.Property(p => p.ExchangeRateSourceNote).HasMaxLength(500);
            builder.Property(p => p.TaxLabel).HasMaxLength(120);
            builder.Property(p => p.ShareTokenHash).HasMaxLength(64);
            builder.HasIndex(p => p.ShareTokenHash).IsUnique();

            builder.HasMany(p => p.Lines)
                .WithOne(l => l.Project)
                .HasForeignKey(l => l.ProjectId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasMany(p => p.Changes)
                .WithOne(c => c.Project)
                .HasForeignKey(c => c.ProjectId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }

    public class ProjectLineConfig : IEntityTypeConfiguration<ProjectLine>
    {
        public void Configure(EntityTypeBuilder<ProjectLine> builder)
        {
            CustomerProjectKeys.Configure(builder);
            builder.Property(l => l.PartNumber).IsRequired().HasMaxLength(128);
            builder.Property(l => l.Description).IsRequired().HasMaxLength(4000);
            builder.Property(l => l.Kind).IsRequired();
            builder.Property(l => l.PilotQuantity).IsRequired();
            builder.Property(l => l.Status).IsRequired().HasDefaultValue(ProjectLineStatus.PendingSupplier);
            builder.Property(l => l.CustomerNeed).HasMaxLength(4000);
            builder.Property(l => l.LeadTime).HasMaxLength(500);
            builder.Property(l => l.Shipping).HasMaxLength(500);
            builder.HasIndex(l => new { l.ProjectId, l.SortOrder });

            builder.HasMany(l => l.Options)
                .WithOne(o => o.Line)
                .HasForeignKey(o => o.ProjectLineId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasMany(l => l.FileLinks)
                .WithOne(f => f.Line)
                .HasForeignKey(f => f.ProjectLineId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }

    public class ProjectLineOptionConfig : IEntityTypeConfiguration<ProjectLineOption>
    {
        public void Configure(EntityTypeBuilder<ProjectLineOption> builder)
        {
            CustomerProjectKeys.Configure(builder);
            builder.Property(o => o.Label).IsRequired().HasMaxLength(200);
            builder.Property(o => o.SupplierName).HasMaxLength(200);
            builder.Property(o => o.UnitCost).HasPrecision(18, 4);
            builder.Property(o => o.CostCurrency).IsRequired();
            builder.Property(o => o.MarkupPercentOverride).HasPrecision(9, 4);
            builder.Property(o => o.CustomerNote).HasMaxLength(2000);
            builder.HasIndex(o => new { o.ProjectLineId, o.SortOrder });
        }
    }

    public class ProjectLineFileConfig : IEntityTypeConfiguration<ProjectLineFile>
    {
        public void Configure(EntityTypeBuilder<ProjectLineFile> builder)
        {
            CustomerProjectKeys.Configure(builder);
            builder.Property(f => f.Url).IsRequired().HasMaxLength(2000);
            builder.Property(f => f.Label).HasMaxLength(200);
            builder.HasIndex(f => new { f.ProjectLineId, f.SortOrder });
        }
    }

    public class ProjectChangeConfig : IEntityTypeConfiguration<ProjectChange>
    {
        public void Configure(EntityTypeBuilder<ProjectChange> builder)
        {
            CustomerProjectKeys.Configure(builder);
            builder.Property(c => c.PartNumber).HasMaxLength(128);
            builder.Property(c => c.OptionLabel).HasMaxLength(200);
            builder.Property(c => c.Field).IsRequired().HasMaxLength(64);
            builder.Property(c => c.OldValue).HasMaxLength(4000);
            builder.Property(c => c.NewValue).HasMaxLength(4000);
            builder.Property(c => c.ChangedBy).IsRequired().HasMaxLength(200);
            builder.HasIndex(c => new { c.ProjectId, c.CreatedDate });

            builder.HasOne(c => c.Line)
                .WithMany()
                .HasForeignKey(c => c.ProjectLineId)
                .OnDelete(DeleteBehavior.SetNull)
                .IsRequired(false);

            builder.HasOne(c => c.Option)
                .WithMany()
                .HasForeignKey(c => c.ProjectLineOptionId)
                .OnDelete(DeleteBehavior.SetNull)
                .IsRequired(false);
        }
    }

    internal static class CustomerProjectKeys
    {
        public static void Configure<T>(EntityTypeBuilder<T> builder) where T : class, IBaseModel
        {
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).ValueGeneratedOnAdd();
            builder.Property(x => x.CreatedDate).IsRequired();
            builder.Property(x => x.LastModified).IsRequired();
        }
    }
}
