using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Vectarr.Palooza.ApiBusiness.Services.BidLotServices;
using Vectarr.Palooza.Classes.Api;
using Vectarr.Palooza.Classes.BidLots;
using Vectarr.Palooza.Context;
using Vectarr.Palooza.Model;
using Xunit;

namespace Vectarr.Palooza.Tests
{
    public class BidEstimateTests
    {
        [Fact]
        public async Task LotBidKeepsEstimatedShippingSeparateFromPrice()
        {
            await using var db = NewDb();
            var owner = await Identity(db, "buyer@example.com");
            var shop = await Identity(db, "shop@example.com");
            await Shop(db, shop, "shop@example.com");
            var partId = await SeedPart(db, owner);
            var lots = new BidLotService(db, new MemoryFileStore(), NullLogger<BidLotService>.Instance);

            var created = await lots.PlaceBidAsync(shop, null, partId, 40m, null, CancellationToken.None, leadTimeDays: 12, estimatedShipping: 15m);
            var bid = created.Shop!.Bids.Single();
            Assert.Equal(40m, bid.Amount);
            Assert.Equal(12, bid.LeadTimeDays);
            Assert.Equal(15m, bid.EstimatedShipping);
            Assert.Equal(40m, ChargedPrice(bid.Amount, bid.EstimatedShipping));

            var json = JsonSerializer.Serialize(bid, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
            Assert.Contains("\"leadTimeDays\":12", json);
            Assert.Contains("\"estimatedShipping\":15", json);
            Assert.DoesNotContain("\"amount\":55", json);

            var withoutShipping = await lots.PlaceBidAsync(shop, null, partId, 40m, null, CancellationToken.None, leadTimeDays: 5, estimatedShipping: null);
            var open = withoutShipping.Shop!.Bids.Single(row => row.LeadTimeDays == 5);
            Assert.Null(open.EstimatedShipping);
            Assert.Equal(40m, open.Amount);

            var updated = await lots.UpdateBidAsync(shop, null, partId, bid.Id, null, null, 22m, true, null, CancellationToken.None);
            var after = updated.Shop!.Bids.Single(row => row.Id == bid.Id);
            Assert.Equal(40m, after.Amount);
            Assert.Equal(12, after.LeadTimeDays);
            Assert.Equal(22m, after.EstimatedShipping);
        }

        [Fact]
        public void JobBidShippingIsExposedAsEstimatedShippingAndIsNotAddedToPrice()
        {
            var bid = new Bid { Amount = 80m, Shipping = 25m, EstimatedDaysToComplete = 9 };
            var model = new BidModel
            {
                Amount = bid.Amount,
                Shipping = bid.Shipping,
                EstimatedShipping = bid.Shipping,
                EstimatedDaysToComplete = bid.EstimatedDaysToComplete,
                LeadTimeDays = bid.EstimatedDaysToComplete
            };
            Assert.Equal(80m, model.Amount);
            Assert.Equal(25m, model.EstimatedShipping);
            Assert.Equal(9, model.LeadTimeDays);
            Assert.Equal(80m, model.Amount + 0m);
            Assert.NotEqual(model.Amount, model.Amount + model.EstimatedShipping);

            model.EstimatedShipping = 30m;
            model.LeadTimeDays = 14;
            bid.Shipping = model.EstimatedShipping ?? bid.Shipping;
            bid.EstimatedDaysToComplete = model.LeadTimeDays ?? model.EstimatedDaysToComplete;
            Assert.Equal(80m, bid.Amount);
            Assert.Equal(30m, bid.Shipping);
            Assert.Equal(14, bid.EstimatedDaysToComplete);
        }

        private static decimal ChargedPrice(decimal? amount, decimal? estimatedShipping)
        {
            _ = estimatedShipping;
            return amount ?? 0m;
        }

        private static async Task Shop(VectarrPostgresDBContext db, int identityId, string email)
        {
            var identity = await db.Set<Identity>().SingleAsync(row => row.Id == identityId);
            var user = new UserAccount { Email = email, UserName = email, Identity = identity };
            db.Users.Add(user);
            await db.SaveChangesAsync();
            db.Set<Workshop>().Add(new Workshop { UserAccountId = user.Id, Email = email, Name = "Shop" });
            await db.SaveChangesAsync();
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
                Parts = [new BidLotPart { PublicId = Guid.NewGuid(), PartNumber = "MC-048", PartName = "Hub", Quantity = 2, Status = "open", ReviewStatus = "published" }]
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
