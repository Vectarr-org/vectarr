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
    public class BidLotServiceTests
    {
        [Fact]
        public async Task OwnerCannotReadAnotherBuyersLot()
        {
            await using var db = NewDb();
            var first = await Identity(db, "buyer-a@example.com");
            var second = await Identity(db, "buyer-b@example.com");
            var service = Service(db);
            var created = await service.SubmitAsync(JsonRequest(first, "LOT-A"), CancellationToken.None);
            Assert.Equal(201, created.StatusCode);
            var id = created.Bulk!.Lots[0].Id;
            var hidden = await service.GetAsync(second, id, null, null, CancellationToken.None);
            Assert.Equal(404, hidden.StatusCode);
        }

        [Fact]
        public async Task PublicListShowsOnlyAdminPublishedPartsAndNoPriceOrPostal()
        {
            await using var db = NewDb();
            var owner = await Identity(db, "buyer-a@example.com");
            var service = Service(db);
            var created = await service.SubmitAsync(JsonRequest(owner, "LOT-A"), CancellationToken.None);
            var lotId = created.Bulk!.Lots[0].Id;
            var before = await service.ListPublicAsync(CancellationToken.None);
            Assert.Empty(before.Lots);

            Assert.True(await service.SetPublishedAsync(lotId, true, CancellationToken.None));
            var cards = await service.ListPublicAsync(CancellationToken.None);
            Assert.Single(cards.Lots);
            var card = cards.Lots[0];
            Assert.Equal("BRK-001", card.PartNumber);
            Assert.Equal("Austin", card.City);
            Assert.Equal("TX", card.State);
            Assert.Equal("US", card.Country);
            Assert.Equal("cnc", card.ProcessKind);
            Assert.Equal("open", card.Status);
            var json = JsonSerializer.Serialize(cards);
            Assert.DoesNotContain("78702", json);
            Assert.DoesNotContain("buyer-a@example.com", json);
            Assert.Empty(BidLotBuyerJson.FindForbidden(JsonDocument.Parse(json).RootElement));

            var one = await service.GetPublicAsync(card.Id, CancellationToken.None);
            Assert.NotNull(one);
            Assert.Equal(card.Id, one!.Id);
            Assert.Null(await service.GetPublicAsync(lotId.ToString("D"), CancellationToken.None));

            Assert.True(await service.SetPublishedAsync(lotId, false, CancellationToken.None));
            Assert.Empty((await service.ListPublicAsync(CancellationToken.None)).Lots);
            Assert.Null(await service.GetPublicAsync(card.Id, CancellationToken.None));
        }

        [Fact]
        public async Task BuyerResponseDoesNotLeakSupplierCostOrMarkup()
        {
            await using var db = NewDb();
            var owner = await Identity(db, "buyer-a@example.com");
            var service = Service(db);
            var created = await service.SubmitAsync(JsonRequest(owner, "LOT-A"), CancellationToken.None);
            var lot = await db.BidLots.Include(row => row.Parts).ThenInclude(part => part.Bids)
                .SingleAsync(row => row.PublicId == created.Bulk!.Lots[0].Id);
            lot.Parts.Single().Bids.Add(new BidLotReceivedBid
            {
                PublicId = Guid.NewGuid(),
                Status = "received",
                Amount = 40m,
                Currency = "usd",
                Notes = "Quoted as drawn",
                ReceivedAt = DateTime.UtcNow,
                WorkshopId = 9,
                SupplierName = "Secret Shop",
                UnitCost = 11.11m,
                MarkupPercent = 30m,
                InternalNotes = "do not show"
            });
            await db.SaveChangesAsync();

            var loaded = await service.GetAsync(owner, lot.PublicId, null, null, CancellationToken.None);
            var json = JsonSerializer.Serialize(loaded.Lot);
            Assert.Contains("Quoted as drawn", json);
            Assert.Contains("40", json);
            Assert.DoesNotContain("Secret Shop", json);
            Assert.DoesNotContain("11.11", json);
            Assert.DoesNotContain("do not show", json);
            Assert.Empty(BidLotBuyerJson.FindForbidden(JsonDocument.Parse(json).RootElement));
            Assert.Equal("bidsReceived", loaded.Lot!.Parts[0].Status);
        }

        [Fact]
        public async Task ApiKeyIsHashedScopedAndRevocable()
        {
            await using var db = NewDb();
            var firstIdentity = await Identity(db, "buyer-a@example.com");
            var secondIdentity = await Identity(db, "buyer-b@example.com");
            var firstUser = await User(db, firstIdentity, "buyer-a@example.com");
            var secondUser = await User(db, secondIdentity, "buyer-b@example.com");
            var keys = new BuyerApiKeyService(db);
            var created = await keys.CreateAsync(firstIdentity, firstUser, "quoting agent", CancellationToken.None);
            Assert.StartsWith("vbk_", created.Secret);
            var stored = await db.BuyerApiKeys.SingleAsync();
            Assert.DoesNotContain(created.Secret, stored.KeyHash);
            Assert.Equal(BuyerApiKeyCodec.Hash(created.Secret), stored.KeyHash);

            var principal = await keys.AuthenticateAsync(created.Secret, CancellationToken.None);
            Assert.Equal(firstIdentity, principal!.IdentityId);
            Assert.Equal("buyer-a@example.com", principal.Email);
            Assert.Single((await keys.ListAsync(firstIdentity, CancellationToken.None)).Keys);
            Assert.Empty((await keys.ListAsync(secondIdentity, CancellationToken.None)).Keys);
            Assert.False(await keys.RevokeAsync(secondIdentity, created.Id, CancellationToken.None));
            Assert.True(await keys.RevokeAsync(firstIdentity, created.Id, CancellationToken.None));
            Assert.Null(await keys.AuthenticateAsync(created.Secret, CancellationToken.None));
            Assert.NotEqual(firstUser, secondUser);
        }

        [Fact]
        public async Task SameClientReferenceReplaysAndADifferentBodyConflicts()
        {
            await using var db = NewDb();
            var owner = await Identity(db, "buyer-a@example.com");
            var service = Service(db);
            var first = await service.SubmitAsync(JsonRequest(owner, "LOT-A"), CancellationToken.None);
            var second = await service.SubmitAsync(JsonRequest(owner, "LOT-A"), CancellationToken.None);
            Assert.Equal(200, second.StatusCode);
            Assert.True(second.Bulk!.Replayed);
            Assert.Equal(first.Bulk!.Lots[0].Id, second.Bulk.Lots[0].Id);

            var changed = JsonRequest(owner, "LOT-A");
            var conflict = await service.SubmitAsync(new BidLotSubmitRequest
            {
                OwnerIdentityId = owner,
                ManifestText = changed.ManifestText!.Replace("\"quantity\": 4", "\"quantity\": 9"),
                ManifestFormat = "json",
                Route = "POST /api/bid-lots"
            }, CancellationToken.None);
            Assert.Equal(409, conflict.StatusCode);
        }

        private static BidLotSubmitRequest JsonRequest(int ownerId, string clientReference)
        {
            var json = """
                {
                  "clientReference": "LOT-A",
                  "name": "Example lot",
                  "shipTo": { "city": "Austin", "state": "TX", "postalCode": "78702", "country": "US" },
                  "parts": [
                    { "partNumber": "BRK-001", "partName": "Bracket", "quantity": 4, "material": "6061-T6", "process": "CNC milling" }
                  ]
                }
                """.Replace("LOT-A", clientReference);
            return new BidLotSubmitRequest
            {
                OwnerIdentityId = ownerId,
                ManifestText = json,
                ManifestFormat = "json",
                Route = "POST /api/bid-lots"
            };
        }

        private static BidLotService Service(VectarrPostgresDBContext db)
        {
            return new BidLotService(db, new MemoryFileStore(), NullLogger<BidLotService>.Instance);
        }

        private static async Task<int> Identity(VectarrPostgresDBContext db, string email)
        {
            var identity = new Identity { EmailAddress = email };
            db.Add(identity);
            await db.SaveChangesAsync();
            return identity.Id;
        }

        private static async Task<int> User(VectarrPostgresDBContext db, int identityId, string email)
        {
            var identity = await db.Set<Identity>().SingleAsync(row => row.Id == identityId);
            var user = new UserAccount
            {
                UserName = email,
                Email = email,
                Identity = identity
            };
            db.Users.Add(user);
            await db.SaveChangesAsync();
            return user.Id;
        }

        private static VectarrPostgresDBContext NewDb()
        {
            var options = new DbContextOptionsBuilder<VectarrPostgresDBContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;
            return new VectarrPostgresDBContext(options);
        }

        private sealed class MemoryFileStore : IBidLotFileStore
        {
            public Task<StoredBidLotFile> SaveAsync(string originalFileName, Stream content, CancellationToken cancellationToken)
            {
                return Task.FromResult(new StoredBidLotFile(Guid.NewGuid().ToString("N"), 1, "application/octet-stream"));
            }

            public Stream OpenRead(string storedFileName) => throw new FileNotFoundException();
        }
    }
}
