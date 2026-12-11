using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Vectarr.Palooza.ApiBusiness.Services.BidLotServices;
using Vectarr.Palooza.Classes.BidLots;
using Vectarr.Palooza.Context;
using Vectarr.Palooza.CoreClasses.Enums;
using Vectarr.Palooza.Model;
using Xunit;

namespace Vectarr.Palooza.Tests
{
    public class OffPlatformContactTests
    {
        [Fact]
        public void MachiningTextIsNotContact()
        {
            const string text = "Part MC-048 is 36 x 36 mm with an M4x0.7 thread, ISO 2768 and IS 2062, tolerance ±0.1 mm, material 6061-T6, qty 10, 100mm blank. See hub.stp and drawing.pdf. Callout A is 12 mm.";
            Assert.Empty(OffPlatformContactDetector.Scan(text));
        }

        [Theory]
        [InlineData("buyer@example.com", "email")]
        [InlineData("write jane at vectarr dot com", "emailObfuscated")]
        [InlineData("Call +91 98765 43210", "phone")]
        [InlineData("US shop (512) 555-0199", "phone")]
        [InlineData("digits 5 1 2 5 5 5 0 1 9 9", "phoneObfuscated")]
        [InlineData("https://shop.example/quote", "url")]
        [InlineData("see shop.example.com", "domain")]
        [InlineData("message me on whatsapp", "social")]
        [InlineData("my handle is @machine_shop", "handle")]
        [InlineData("please call me about the bore", "contactPhrase")]
        [InlineData("text me", "contactPhrase")]
        [InlineData("reach me at the dock", "contactPhrase")]
        public void ContactPatternsMatch(string text, string pattern)
        {
            var matches = OffPlatformContactDetector.Scan(text);
            Assert.Contains(matches, match => match.Pattern == pattern);
            Assert.All(matches, match => Assert.InRange(match.Start, 0, text.Length - 1));
        }

        [Fact]
        public async Task AMatchIsHeldAndAnAdminCanPublishIt()
        {
            await using var db = NewDb();
            var owner = await Identity(db, "buyer@example.com");
            var shop = await Identity(db, "shop@example.com");
            var admin = await Identity(db, "admin@example.com");
            var partId = await SeedPart(db, owner);
            var moderation = new ContactModerationService(db);
            var qa = new PartQaService(db, NullLogger<PartQaService>.Instance, moderation: moderation);

            var asked = await qa.AskAsync(partId, shop, 4, "Email me at shop@example.com", CancellationToken.None);
            Assert.Equal(201, asked.StatusCode);
            Assert.Equal("underReview", asked.Question!.ReviewStatus);
            Assert.Contains("shop@example.com", asked.Question.Body);
            var listed = await qa.ListAsync(partId, null, null, CancellationToken.None);
            Assert.Null(listed.Questions!.Questions[0].Body);
            Assert.Equal("underReview", listed.Questions.Questions[0].ReviewStatus);

            var denied = await moderation.ListAsync(false, "open", null, null, CancellationToken.None);
            Assert.Equal(403, denied.StatusCode);
            var flags = await moderation.ListAsync(true, "open", "question", shop, CancellationToken.None);
            var list = Assert.IsType<ContactFlagListResponse>(flags.Body);
            Assert.Equal(1, list.Flags[0].AuthorHitCount);
            Assert.Contains("email", list.Flags[0].Patterns);
            var detail = await moderation.GetAsync(true, list.Flags[0].Id, CancellationToken.None);
            var full = Assert.IsType<ContactFlagDetail>(detail.Body);
            Assert.Contains("shop@example.com", full.FullText);
            Assert.True(full.Matches[0].Length > 0);

            Assert.Equal(204, (await moderation.ClearAsync(true, admin, list.Flags[0].Id, "False positive", CancellationToken.None)).StatusCode);
            var published = await qa.ListAsync(partId, null, null, CancellationToken.None);
            Assert.Contains("shop@example.com", published.Questions!.Questions[0].Body);
            var audits = await moderation.AuditsAsync(true, CancellationToken.None);
            Assert.Contains("clear", System.Text.Json.JsonSerializer.Serialize(audits.Body));
        }

        [Fact]
        public async Task AContactMatchDoesNotBanAndABanRequiresTheAdminEndpointReason()
        {
            await using var db = NewDb();
            var owner = await Identity(db, "buyer@example.com");
            var shop = await Identity(db, "shop@example.com");
            var admin = await Identity(db, "admin@example.com");
            var partId = await SeedPart(db, owner);
            var moderation = new ContactModerationService(db);
            var qa = new PartQaService(db, NullLogger<PartQaService>.Instance, moderation: moderation);
            var asked = await qa.AskAsync(partId, shop, 4, "Email shop@example.com or call +91 98765 43210", CancellationToken.None);
            Assert.Equal(201, asked.StatusCode);
            Assert.Equal("underReview", asked.Question!.ReviewStatus);
            Assert.Equal(0, await db.AccountBans.CountAsync());

            var missingReason = await moderation.BanUserAsync(true, admin, shop, "  ", CancellationToken.None);
            Assert.Equal(400, missingReason.StatusCode);
            Assert.Equal("reason_required", missingReason.Code);
            var notAdmin = await moderation.BanUserAsync(false, admin, shop, "Repeated contact attempts", CancellationToken.None);
            Assert.Equal(403, notAdmin.StatusCode);
            Assert.Equal(0, await db.AccountBans.CountAsync());
            Assert.Equal(0, await db.ModerationAudits.CountAsync(row => row.Action == "banUser"));

            var banned = await moderation.BanUserAsync(true, admin, shop, "Repeated contact attempts", CancellationToken.None);
            Assert.Equal(204, banned.StatusCode);
            Assert.Equal(1, await db.AccountBans.CountAsync(row => row.IdentityId == shop && row.LiftedAt == null && row.Reason == "Repeated contact attempts"));
        }

        [Fact]
        public async Task ABanBlocksWritesAndLeavesPublishedPartsAndAwardedBids()
        {
            await using var db = NewDb();
            var owner = await Identity(db, "buyer@example.com");
            var shop = await Identity(db, "shop@example.com");
            var admin = await Identity(db, "admin@example.com");
            var shopIdentity = await db.Set<Identity>().SingleAsync(row => row.Id == shop);
            var user = new UserAccount { Email = "shop@example.com", UserName = "shop@example.com", Identity = shopIdentity };
            db.Users.Add(user);
            await db.SaveChangesAsync();
            var workshop = new Workshop { UserAccountId = user.Id, Email = "shop@example.com" };
            db.Set<Workshop>().Add(workshop);
            await db.SaveChangesAsync();
            var partId = await SeedPart(db, owner);
            var part = await db.BidLotParts.Include(row => row.BidLot).SingleAsync(row => row.PublicId == partId);
            db.BidLotReceivedBids.Add(new BidLotReceivedBid { PublicId = Guid.NewGuid(), BidLotPartId = part.Id, WorkshopId = workshop.Id, Status = BidLotBidStatuses.Received, ReceivedAt = DateTime.UtcNow });
            db.BidLotReceivedBids.Add(new BidLotReceivedBid { PublicId = Guid.NewGuid(), BidLotPartId = part.Id, WorkshopId = workshop.Id, Status = BidLotBidStatuses.Awarded, ReceivedAt = DateTime.UtcNow });
            db.Set<Bid>().Add(new Bid { WorkshopId = workshop.Id, JobId = 1, Status = BidStatusEnum.Pending, Amount = 10 });
            db.Set<Bid>().Add(new Bid { WorkshopId = workshop.Id, JobId = 1, Status = BidStatusEnum.Accepted, Amount = 20 });
            var key = new BuyerApiKey { PublicId = Guid.NewGuid(), OwnerIdentityId = shop, OwnerUserId = user.Id, Name = "agent", KeyPrefix = "vbk_test", KeyHash = "abc" };
            db.BuyerApiKeys.Add(key);
            await db.SaveChangesAsync();
            var workshopId = workshop.Id;

            var moderation = new ContactModerationService(db);
            var qa = new PartQaService(db, NullLogger<PartQaService>.Instance, moderation: moderation);
            var lots = new BidLotService(db, new MemoryFileStore(), NullLogger<BidLotService>.Instance, qa: qa, moderation: moderation);
            Assert.Equal(204, (await moderation.BanUserAsync(true, admin, shop, "Repeated contact attempts", CancellationToken.None)).StatusCode);

            var upload = await lots.SubmitAsync(new BidLotSubmitRequest
            {
                OwnerIdentityId = shop,
                ManifestText = """{"name":"Example","parts":[{"partNumber":"MC-048","partName":"Hub","quantity":1}]}""",
                ManifestFormat = "json"
            }, CancellationToken.None);
            var asked = await qa.AskAsync(partId, shop, workshopId, "What is the tolerance?", CancellationToken.None);
            var answered = await qa.AnswerAsync(partId, Guid.NewGuid(), shop, "No", CancellationToken.None);
            var bid = await lots.PlaceBidAsync(shop, key.PublicId, partId, 12, "two weeks", workshopId, CancellationToken.None);
            Assert.Equal(403, upload.StatusCode);
            Assert.Equal("account_banned", upload.Code);
            Assert.Equal(403, asked.StatusCode);
            Assert.Equal("account_banned", asked.Code);
            Assert.Equal(403, answered.StatusCode);
            Assert.Equal(403, bid.StatusCode);

            var bannedKey = await db.BuyerApiKeys.SingleAsync();
            Assert.NotNull(bannedKey.BannedAt);
            var cards = await lots.ListPublicAsync(CancellationToken.None);
            Assert.Contains(cards.Lots, card => card.Id == partId.ToString("D"));
            var lotBids = await db.BidLotReceivedBids.ToListAsync();
            Assert.Contains(lotBids, row => row.Status == BidLotBidStatuses.Withdrawn);
            Assert.Contains(lotBids, row => row.Status == BidLotBidStatuses.Awarded);
            var jobBids = await db.Set<Bid>().ToListAsync();
            Assert.Contains(jobBids, row => row.Status == BidStatusEnum.Withdrawn && row.Amount == 10);
            Assert.Contains(jobBids, row => row.Status == BidStatusEnum.Accepted && row.Amount == 20);
            Assert.Equal(1, await db.ModerationAudits.CountAsync(row => row.Action == "banUser" && row.Reason == "Repeated contact attempts"));
        }

        private static async Task<Guid> SeedPart(VectarrPostgresDBContext db, int ownerId)
        {
            var lot = new BidLot
            {
                PublicId = Guid.NewGuid(),
                OwnerIdentityId = ownerId,
                ReferenceNumber = "BL-" + Guid.NewGuid().ToString("N")[..6],
                Name = "Example",
                Status = "open",
                ReviewStatus = "published",
                PublishedAt = DateTime.UtcNow,
                Parts =
                [
                    new BidLotPart { PublicId = Guid.NewGuid(), PartNumber = "MC-048", PartName = "Hub", Quantity = 2, Status = "open", ReviewStatus = "published" }
                ]
            };
            db.BidLots.Add(lot);
            await db.SaveChangesAsync();
            return lot.Parts.Single().PublicId;
        }

        private static async Task<int> Identity(VectarrPostgresDBContext db, string email)
        {
            var identity = new Identity { EmailAddress = email };
            db.Add(identity);
            await db.SaveChangesAsync();
            return identity.Id;
        }

        private static VectarrPostgresDBContext NewDb()
        {
            var options = new DbContextOptionsBuilder<VectarrPostgresDBContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
            return new VectarrPostgresDBContext(options);
        }

        private sealed class MemoryFileStore : IBidLotFileStore
        {
            public Task<StoredBidLotFile> SaveAsync(string originalFileName, Stream content, CancellationToken cancellationToken)
            {
                return Task.FromResult(new StoredBidLotFile(originalFileName, 0, "application/octet-stream"));
            }

            public Stream OpenRead(string storedFileName) => Stream.Null;
        }
    }
}
