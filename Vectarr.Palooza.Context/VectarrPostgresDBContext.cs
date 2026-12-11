using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore;
using Vectarr.Palooza.Model;

namespace Vectarr.Palooza.Context
{
    public class VectarrPostgresDBContext : IdentityDbContext<UserAccount, IdentityRole<int>, int>
    {
        public DbSet<SiteFunnelDailyCount> SiteFunnelDailyCounts { get; set; } = null!;
        public DbSet<Project> Projects { get; set; } = null!;
        public DbSet<ProjectLine> ProjectLines { get; set; } = null!;
        public DbSet<ProjectLineOption> ProjectLineOptions { get; set; } = null!;
        public DbSet<ProjectLineFile> ProjectLineFiles { get; set; } = null!;
        public DbSet<ProjectChange> ProjectChanges { get; set; } = null!;

        public VectarrPostgresDBContext(DbContextOptions<VectarrPostgresDBContext> options) : base(options)
        {
            ChangeTracker.LazyLoadingEnabled = true;

        }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            // Identity key columns are varchar(128) in the existing database. Current
            // package conventions would otherwise map them as unlimited text and a new
            // migration would alter AspNetUserLogins and AspNetUserTokens.
            builder.Entity<IdentityUserLogin<int>>(login =>
            {
                login.Property(x => x.LoginProvider).HasMaxLength(128);
                login.Property(x => x.ProviderKey).HasMaxLength(128);
            });
            builder.Entity<IdentityUserToken<int>>(token =>
            {
                token.Property(x => x.LoginProvider).HasMaxLength(128);
                token.Property(x => x.Name).HasMaxLength(128);
            });

            builder.ApplyConfigurationsFromAssembly(GetType().Assembly);
        }
    }
}
