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
        public DbSet<BidLot> BidLots { get; set; } = null!;
        public DbSet<BidLotPart> BidLotParts { get; set; } = null!;
        public DbSet<BidLotFile> BidLotFiles { get; set; } = null!;
        public DbSet<BidLotReceivedBid> BidLotReceivedBids { get; set; } = null!;
        public DbSet<BuyerApiKey> BuyerApiKeys { get; set; } = null!;
        public DbSet<ApiIdempotencyRecord> ApiIdempotencyRecords { get; set; } = null!;
public DbSet<BuyerWebhook> BuyerWebhooks { get; set; } = null!;
        public DbSet<BuyerWebhookDelivery> BuyerWebhookDeliveries { get; set; } = null!;
        public DbSet<BidLotPartQuestion> BidLotPartQuestions { get; set; } = null!;
        public DbSet<BidLotPartAnswer> BidLotPartAnswers { get; set; } = null!;
        public DbSet<BidLotPartEvent> BidLotPartEvents { get; set; } = null!;
        public DbSet<ContactFlag> ContactFlags { get; set; } = null!;
        public DbSet<ModerationAudit> ModerationAudits { get; set; } = null!;
        public DbSet<AccountBan> AccountBans { get; set; } = null!;
        public DbSet<BuyerProject> BuyerProjects { get; set; } = null!;
        public DbSet<BuyerProjectLot> BuyerProjectLots { get; set; } = null!;
        public DbSet<BuyerProjectPackage> BuyerProjectPackages { get; set; } = null!;
        public DbSet<BuyerProjectPackageLot> BuyerProjectPackageLots { get; set; } = null!;
        public DbSet<BuyerProjectBid> BuyerProjectBids { get; set; } = null!;
        public DbSet<BuyerProjectBidPart> BuyerProjectBidParts { get; set; } = null!;
        public DbSet<BuyerProjectBidLotAmount> BuyerProjectBidLotAmounts { get; set; } = null!;
        public DbSet<BuyerProjectAward> BuyerProjectAwards { get; set; } = null!;
        public DbSet<BuyerProjectPartState> BuyerProjectPartStates { get; set; } = null!;
        public DbSet<BuyerProjectPartEvent> BuyerProjectPartEvents { get; set; } = null!;
        public DbSet<BuyerProjectOrder> BuyerProjectOrders { get; set; } = null!;
        public DbSet<BuyerProjectOrderLine> BuyerProjectOrderLines { get; set; } = null!;
        public DbSet<BuyerProjectOrderLinePart> BuyerProjectOrderLineParts { get; set; } = null!;
        public DbSet<PackageUpload> PackageUploads { get; set; } = null!;
        public DbSet<PackageUploadAlert> PackageUploadAlerts { get; set; } = null!;
        public DbSet<Project> Projects { get; set; } = null!;
        public DbSet<ProjectLine> ProjectLines { get; set; } = null!;
        public DbSet<ProjectLineOption> ProjectLineOptions { get; set; } = null!;
        public DbSet<ProjectLineFile> ProjectLineFiles { get; set; } = null!;
        public DbSet<ProjectChange> ProjectChanges { get; set; } = null!;
        public DbSet<ProcessedStripeEvent> ProcessedStripeEvents { get; set; } = null!;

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
