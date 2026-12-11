using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Vectarr.Palooza.ApiBusiness.Services.BidLotServices;
using Vectarr.Palooza.Classes.BidLots;
using Vectarr.Palooza.Context;
using Vectarr.Palooza.Model;
using Xunit;

namespace Vectarr.Palooza.Tests
{
    public class ShopBidPrivacyTests
    {
        private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

        [Fact]
        public async Task ShopBidResponseHidesOtherBidsAndBuyerShipTo()
        {
            await using var db = NewDb();
            var buyer = await Identity(db, "buyer@example.com");
            var shopA = await Identity(db, "shop-a@example.com");
            var shopB = await Identity(db, "shop-b@example.com");
            var workshopB = await Shop(db, shopB, "shop-b@example.com", "Rival Machine");
            await Shop(db, shopA, "shop-a@example.com", "Alpha Shop");
            var partId = await SeedPart(db, buyer, "78702");
            var part = await db.BidLotParts.Include(row => row.BidLot).SingleAsync(row => row.PublicId == partId);
            db.BidLotReceivedBids.Add(new BidLotReceivedBid
            {
                PublicId = Guid.NewGuid(),
                BidLotPartId = part.Id,
                WorkshopId = workshopB,
                Status = BidLotBidStatuses.Received,
                Amount = 999.5m,
                EstimatedShipping = 40m,
                LeadDays = 3,
                Notes = "rival-secret-note",
                SupplierName = "Rival Machine",
                ReceivedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync();

            var lots = Service(db);
            var placed = await lots.PlaceBidAsync(shopA, null, partId, 40m, "my-note", CancellationToken.None, leadTimeDays: 12, estimatedShipping: 15m);
            Assert.Equal(201, placed.StatusCode);
            var json = JsonSerializer.Serialize(placed.Shop, Json);
            Assert.Contains("\"amount\":40", json);
            Assert.Contains("\"estimatedShipping\":15", json);
            Assert.Contains("\"leadTimeDays\":12", json);
            Assert.Equal(40m, placed.Shop!.Bids.Single().Amount);
            Assert.DoesNotContain("999.5", json);
            Assert.DoesNotContain("rival-secret-note", json);
            Assert.DoesNotContain("78702", json);
            Assert.DoesNotContain("Rival Machine", json);
            Assert.DoesNotContain("supplierName", json, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("workshopId", json, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("postal", json, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("buyer@example.com", json);

            var buyerView = JsonSerializer.Serialize(BidLotMapper.ToBuyer(part.BidLot), Json);
            Assert.DoesNotContain("supplierName", buyerView, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("workshopId", buyerView, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("ownerIdentity", buyerView, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(typeof(BidLotBidBuyerModel).GetProperties().Select(property => property.Name), name =>
                name.Contains("Workshop", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Supplier", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Identity", StringComparison.OrdinalIgnoreCase));
        }

        [Fact]
        public async Task NonShopAndBuyerKeyCannotBidAndAnotherShopCannotEdit()
        {
            await using var db = NewDb();
            var buyer = await Identity(db, "buyer@example.com");
            var shopA = await Identity(db, "shop-a@example.com");
            var shopB = await Identity(db, "shop-b@example.com");
            await Shop(db, shopA, "shop-a@example.com", "Alpha");
            await Shop(db, shopB, "shop-b@example.com", "Beta");
            var buyerKey = new BuyerApiKey
            {
                PublicId = Guid.NewGuid(),
                OwnerIdentityId = buyer,
                OwnerUserId = 1,
                Name = "buyer-key",
                KeyPrefix = "vbk_buyer",
                KeyHash = "hash"
            };
            db.BuyerApiKeys.Add(buyerKey);
            await db.SaveChangesAsync();
            var partId = await SeedPart(db, buyer, "78702");
            var lots = Service(db);

            var asBuyer = await lots.PlaceBidAsync(buyer, null, partId, 10m, null, CancellationToken.None);
            var asBuyerKey = await lots.PlaceBidAsync(buyer, buyerKey.PublicId, partId, 10m, null, CancellationToken.None);
            Assert.Equal(403, asBuyer.StatusCode);
            Assert.Equal("shop_required", asBuyer.Code);
            Assert.Equal(403, asBuyerKey.StatusCode);
            Assert.Equal("shop_required", asBuyerKey.Code);

            var placed = await lots.PlaceBidAsync(shopA, null, partId, 40m, null, CancellationToken.None, leadTimeDays: 8, estimatedShipping: 5m);
            var bidId = placed.Shop!.Bids.Single().Id;
            var edited = await lots.UpdateBidAsync(shopB, null, partId, bidId, 1m, 1, 1m, true, "taken", CancellationToken.None);
            var withdrawn = await lots.WithdrawBidAsync(shopB, null, partId, bidId, CancellationToken.None);
            Assert.Equal(403, edited.StatusCode);
            Assert.Equal(403, withdrawn.StatusCode);

            var buyerUpdate = await lots.UpdateBidAsync(buyer, buyerKey.PublicId, partId, bidId, 1m, null, null, false, null, CancellationToken.None);
            Assert.Equal(403, buyerUpdate.StatusCode);
            Assert.Equal("shop_required", buyerUpdate.Code);

            var stored = await db.BidLotReceivedBids.SingleAsync(row => row.PublicId == bidId);
            Assert.Equal(40m, stored.UnitCost);
            Assert.Equal(52m, stored.Amount);
            Assert.Equal(8, stored.LeadDays);
            Assert.Equal(5m, stored.EstimatedShipping);
            Assert.Equal(BidLotBidStatuses.Received, stored.Status);
            Assert.Equal(52m, stored.Amount + 0m);
        }

        private static BidLotService Service(VectarrPostgresDBContext db)
        {
            return new BidLotService(db, new MemoryFileStore(), NullLogger<BidLotService>.Instance);
        }

        private static async Task<int> Shop(VectarrPostgresDBContext db, int identityId, string email, string name)
        {
            var identity = await db.Set<Identity>().SingleAsync(row => row.Id == identityId);
            var user = new UserAccount { Email = email, UserName = email, Identity = identity };
            db.Users.Add(user);
            await db.SaveChangesAsync();
            var workshop = new Workshop { UserAccountId = user.Id, Email = email, Name = name };
            db.Set<Workshop>().Add(workshop);
            await db.SaveChangesAsync();
            return workshop.Id;
        }

        private static async Task<Guid> SeedPart(VectarrPostgresDBContext db, int ownerId, string postal)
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
                City = "Austin",
                State = "TX",
                PostalCode = postal,
                Country = "US",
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
