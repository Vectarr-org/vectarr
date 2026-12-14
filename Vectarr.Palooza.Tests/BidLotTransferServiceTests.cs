using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Vectarr.Palooza.ApiBusiness.Services.BidLotServices;
using Vectarr.Palooza.Classes.BidLots;
using Vectarr.Palooza.Context;
using Vectarr.Palooza.Model;
using Xunit;

namespace Vectarr.Palooza.Tests
{
    public class BidLotTransferServiceTests
    {
        [Fact]
        public async Task WholeLotMovesToTheClientAndStaysPrivate()
        {
            var name = Guid.NewGuid().ToString();
            var (admin, client) = await Seed(name);
            var parts = await PartIds(name, admin);

            var result = await Transfer(name, admin, client, parts.Values);

            Assert.Equal(200, result.StatusCode);
            Assert.Equal(3, result.Body!.PartCount);
            Assert.Equal(1, result.Body.LotCount);
            Assert.Equal("client@example.com", result.Body.Account.Email);
            await using var db = NewDb(name);
            var lot = await db.BidLots.Include(row => row.Parts).SingleAsync();
            Assert.Equal(client, lot.OwnerIdentityId);
            Assert.Null(lot.PublishedAt);
            Assert.Equal(3, lot.Parts.Count);
            var lots = Lots(db);
            Assert.Equal(200, (await lots.GetAsync(client, lot.PublicId, null, null, CancellationToken.None)).StatusCode);
            Assert.Equal(404, (await lots.GetAsync(admin, lot.PublicId, null, null, CancellationToken.None)).StatusCode);
        }

        [Fact]
        public async Task SomePartsMoveToACopyOfTheLotAndTheRestStay()
        {
            var name = Guid.NewGuid().ToString();
            var (admin, client) = await Seed(name);
            var parts = await PartIds(name, admin);

            var result = await Transfer(name, admin, client, [parts["P-1"]]);

            Assert.Equal(200, result.StatusCode);
            await using var db = NewDb(name);
            var moved = await Load(db, client);
            var kept = await Load(db, admin);
            Assert.Equal(["P-1"], moved.Parts.Select(part => part.PartNumber));
            Assert.Equal(["P-2", "P-3"], kept.Parts.Select(part => part.PartNumber).Order());
            Assert.Equal(parts["P-1"], moved.Parts.Single().PublicId);
            Assert.Single(moved.Parts.Single().Files);
            Assert.Equal("LOT-A", moved.ClientReference);
            Assert.Equal("Austin", moved.City);
            Assert.NotEqual(kept.ReferenceNumber, moved.ReferenceNumber);
            Assert.Equal(kept.ReferenceFiles.Single().StoredFileName, moved.ReferenceFiles.Single().StoredFileName);
            Assert.NotEqual(kept.ReferenceFiles.Single().PublicId, moved.ReferenceFiles.Single().PublicId);
        }

        [Fact]
        public async Task TheRestOfALotJoinsTheHalfAlreadyMoved()
        {
            var name = Guid.NewGuid().ToString();
            var (admin, client) = await Seed(name);
            var parts = await PartIds(name, admin);
            await Transfer(name, admin, client, [parts["P-1"]]);

            var result = await Transfer(name, admin, client, [parts["P-2"], parts["P-3"]]);

            Assert.Equal(200, result.StatusCode);
            await using var db = NewDb(name);
            var lot = await Load(db, client);
            Assert.Equal(["P-1", "P-2", "P-3"], lot.Parts.Select(part => part.PartNumber).Order());
            Assert.Single(lot.ReferenceFiles);
            Assert.False(await db.BidLots.AnyAsync(row => row.OwnerIdentityId == admin && !row.IsRemoved));
        }

        [Fact]
        public async Task PartsCanMoveBackAfterGoingToTheWrongAccount()
        {
            var name = Guid.NewGuid().ToString();
            var (admin, client) = await Seed(name);
            var parts = await PartIds(name, admin);
            await Transfer(name, admin, client, parts.Values);

            var result = await Transfer(name, client, admin, parts.Values);

            Assert.Equal(200, result.StatusCode);
            await using var db = NewDb(name);
            Assert.Equal(3, (await Load(db, admin)).Parts.Count);
        }

        [Fact]
        public async Task TheSameUploadSentTwiceIsRefused()
        {
            var name = Guid.NewGuid().ToString();
            var (admin, client) = await Seed(name);
            await Transfer(name, admin, client, (await PartIds(name, admin)).Values);
            await Upload(name, admin, "Example lot");

            var result = await Transfer(name, admin, client, (await PartIds(name, admin)).Values);

            Assert.Equal(409, result.StatusCode);
            Assert.Contains("already has these parts", result.Message);
            Assert.Equal(3, (await PartIds(name, admin)).Count);
        }

        [Fact]
        public async Task ADifferentLotWithTheSameReferenceIsRefused()
        {
            var name = Guid.NewGuid().ToString();
            var (admin, client) = await Seed(name);
            await Upload(name, client, "The client's own lot");

            var result = await Transfer(name, admin, client, (await PartIds(name, admin)).Values);

            Assert.Equal(409, result.StatusCode);
            Assert.Contains("LOT-A", result.Message);
            Assert.Contains("different lot", result.Message);
        }

        [Fact]
        public async Task OneBlockedLotStopsTheWholeMove()
        {
            var name = Guid.NewGuid().ToString();
            var (admin, client) = await Seed(name);
            await Upload(name, admin, "Second lot", "LOT-B");
            await using (var db = NewDb(name))
            {
                var lot = await db.BidLots.SingleAsync(row => row.ClientReference == "LOT-B");
                await Lots(db).CancelAsync(admin, lot.PublicId, CancellationToken.None);
            }

            List<Guid> all;
            await using (var db = NewDb(name))
            {
                all = await db.BidLotParts.Select(part => part.PublicId).ToListAsync();
            }

            var result = await Transfer(name, admin, client, all);

            Assert.Equal(409, result.StatusCode);
            Assert.Contains("LOT-B", result.Message);
            await using var after = NewDb(name);
            Assert.Equal(2, await after.BidLots.CountAsync(row => row.OwnerIdentityId == admin));
        }

        [Fact]
        public async Task AwardedPartsAndProjectLotsStay()
        {
            var name = Guid.NewGuid().ToString();
            var (admin, client) = await Seed(name);
            var parts = await PartIds(name, admin);
            await using (var db = NewDb(name))
            {
                (await db.BidLotParts.SingleAsync(part => part.PartNumber == "P-1")).Status = BidLotStatuses.Awarded;
                await db.SaveChangesAsync();
            }

            Assert.Contains("P-1 is already awarded", (await Transfer(name, admin, client, parts.Values)).Message);
            Assert.Equal(200, (await Transfer(name, admin, client, [parts["P-2"]])).StatusCode);

            await using (var db = NewDb(name))
            {
                var lot = await db.BidLots.SingleAsync(row => row.OwnerIdentityId == admin);
                var project = new BuyerProject { PublicId = Guid.NewGuid(), OwnerIdentityId = admin, Name = "Cart", ReferenceNumber = "BP-1" };
                project.Lots.Add(new BuyerProjectLot { BidLotId = lot.Id });
                db.Add(project);
                await db.SaveChangesAsync();
            }

            var result = await Transfer(name, admin, client, [parts["P-3"]]);
            Assert.Equal(409, result.StatusCode);
            Assert.Contains("in a project", result.Message);
            await using var after = NewDb(name);
            Assert.Contains("in a project", (await Service(after).ListAsync(admin, CancellationToken.None))!.Lots.Single().BlockedReason);
        }

        [Fact]
        public async Task PartsNeverBecomePublicByJoiningAPublishedLot()
        {
            var name = Guid.NewGuid().ToString();
            var (admin, client) = await Seed(name);
            var parts = await PartIds(name, admin);
            await Transfer(name, admin, client, [parts["P-1"]]);
            await using (var db = NewDb(name))
            {
                await Lots(db).SetPublishedAsync((await Load(db, client)).PublicId, true, CancellationToken.None);
            }

            var result = await Transfer(name, admin, client, [parts["P-2"]]);

            Assert.Equal(409, result.StatusCode);
            Assert.Contains("published", result.Message);
        }

        [Fact]
        public async Task AHeldLotMovesWholeOnly()
        {
            var name = Guid.NewGuid().ToString();
            var (admin, client) = await Seed(name);
            var parts = await PartIds(name, admin);
            await using (var db = NewDb(name))
            {
                (await db.BidLots.SingleAsync()).ReviewStatus = OffPlatformContactPolicy.UnderReview;
                await db.SaveChangesAsync();
            }

            Assert.Contains("held for review", (await Transfer(name, admin, client, [parts["P-1"]])).Message);
            Assert.Equal(200, (await Transfer(name, admin, client, parts.Values)).StatusCode);
            await using var after = NewDb(name);
            Assert.Equal(OffPlatformContactPolicy.UnderReview, (await Load(after, client)).ReviewStatus);
        }

        [Fact]
        public async Task BadRequestsAreRefused()
        {
            var name = Guid.NewGuid().ToString();
            var (admin, client) = await Seed(name);
            var parts = await PartIds(name, admin);

            Assert.Equal(400, (await Transfer(name, admin, client, [])).StatusCode);
            Assert.Equal(400, (await Transfer(name, admin, admin, parts.Values)).StatusCode);
            Assert.Equal(404, (await Transfer(name, admin, 9999, parts.Values)).StatusCode);
            Assert.Equal(409, (await Transfer(name, client, admin, parts.Values)).StatusCode);
            Assert.Equal(409, (await Transfer(name, admin, client, [Guid.NewGuid()])).StatusCode);

            await using (var db = NewDb(name))
            {
                db.AccountBans.Add(new AccountBan { IdentityId = client, Reason = "Test", BannedByIdentityId = admin });
                await db.SaveChangesAsync();
            }

            Assert.Contains("banned", (await Transfer(name, admin, client, parts.Values)).Message);
        }

        [Fact]
        public async Task TheUploadersListChangesWhenALotLeaves()
        {
            var name = Guid.NewGuid().ToString();
            var (admin, client) = await Seed(name);
            await Upload(name, admin, "Second lot", "LOT-B");
            string before;
            await using (var db = NewDb(name))
            {
                before = (await Lots(db).ListPageAsync(admin, null, null, 1, 25, CancellationToken.None)).ETag;
            }

            List<Guid> first;
            await using (var db = NewDb(name))
            {
                first = await db.BidLotParts.Where(part => part.BidLot!.ClientReference == "LOT-A").Select(part => part.PublicId).ToListAsync();
            }

            await Transfer(name, admin, client, first);

            await using var after = NewDb(name);
            var page = await Lots(after).ListPageAsync(admin, null, before, 1, 25, CancellationToken.None);
            Assert.Equal(200, page.StatusCode);
            Assert.Equal("LOT-B", page.Body!.Lots.Single().ClientReference);
        }

        [Fact]
        public async Task AccountsAreFoundByNameEmailOrCompany()
        {
            var name = Guid.NewGuid().ToString();
            var (_, client) = await Seed(name);
            await using var db = NewDb(name);
            var service = Service(db);

            foreach (var search in new[] { "CLIENT@", "ada ex", "cart works" })
            {
                var found = Assert.Single((await service.SearchAccountsAsync(search, CancellationToken.None)).Accounts);
                Assert.Equal(client, found.Id);
                Assert.Equal("Ada Example", found.Name);
                Assert.Equal("Cart Works", found.Company);
            }

            Assert.Empty((await service.SearchAccountsAsync("a", CancellationToken.None)).Accounts);
            Assert.Empty((await service.SearchAccountsAsync("nobody", CancellationToken.None)).Accounts);
            Assert.Null(await service.ListAsync(9999, CancellationToken.None));
        }

        private static async Task<(int Admin, int Client)> Seed(string name)
        {
            int admin;
            int client;
            await using (var db = NewDb(name))
            {
                admin = await Account(db, "admin@example.com", "Vectarr", "Admin", null);
                client = await Account(db, "client@example.com", "Ada", "Example", "Cart Works");
            }

            await Upload(name, admin, "Example lot");
            return (admin, client);
        }

        private static async Task<int> Account(VectarrPostgresDBContext db, string email, string first, string last, string? company)
        {
            var user = new UserAccount
            {
                UserName = email,
                Email = email,
                Identity = new Identity { EmailAddress = email, FirstName = first, LastName = last },
                Creator = company == null ? null : new Creator { Company = company }
            };
            db.Users.Add(user);
            await db.SaveChangesAsync();
            return user.Identity.Id;
        }

        private static async Task Upload(string name, int owner, string lotName, string reference = "LOT-A")
        {
            var manifest = """
                {
                  "clientReference": "LOT-A",
                  "name": "Example lot",
                  "shipTo": { "city": "Austin", "state": "TX", "country": "US" },
                  "parts": [
                    { "partNumber": "P-1", "quantity": 4, "files": ["p1.step"], "referenceFiles": ["overview.pdf"] },
                    { "partNumber": "P-2", "quantity": 2, "files": ["p2.step"] },
                    { "partNumber": "P-3", "quantity": 1, "files": ["p3.step"] }
                  ]
                }
                """.Replace("LOT-A", reference).Replace("Example lot", lotName);
            await using var db = NewDb(name);
            var result = await Lots(db).SubmitAsync(new BidLotSubmitRequest
            {
                OwnerIdentityId = owner,
                ManifestText = manifest,
                ManifestFormat = "json",
                Files = new[] { "p1.step", "p2.step", "p3.step", "overview.pdf" }.Select(file => new BidLotSubmitFile
                {
                    RelativePath = file,
                    Length = 1,
                    Sha256 = file,
                    Open = () => new MemoryStream([1])
                }).ToList()
            }, CancellationToken.None);
            Assert.Equal(201, result.StatusCode);
        }

        private static async Task<Dictionary<string, Guid>> PartIds(string name, int owner)
        {
            await using var db = NewDb(name);
            var list = await Service(db).ListAsync(owner, CancellationToken.None);
            return list!.Lots.SelectMany(lot => lot.Parts).ToDictionary(part => part.PartNumber, part => part.Id);
        }

        private static async Task<BidLotTransferResult> Transfer(string name, int from, int to, IEnumerable<Guid> parts)
        {
            await using var db = NewDb(name);
            return await Service(db).TransferAsync(1, new BidLotTransferRequest { FromAccountId = from, ToAccountId = to, PartIds = parts.ToList() }, CancellationToken.None);
        }

        private static Task<BidLot> Load(VectarrPostgresDBContext db, int owner)
        {
            return db.BidLots.Include(lot => lot.Parts).ThenInclude(part => part.Files).Include(lot => lot.ReferenceFiles)
                .SingleAsync(lot => lot.OwnerIdentityId == owner && !lot.IsRemoved);
        }

        private static BidLotTransferService Service(VectarrPostgresDBContext db) => new(db, NullLogger<BidLotTransferService>.Instance);

        private static BidLotService Lots(VectarrPostgresDBContext db) => new(db, new MemoryFileStore(), NullLogger<BidLotService>.Instance);

        private static VectarrPostgresDBContext NewDb(string name)
        {
            return new VectarrPostgresDBContext(new DbContextOptionsBuilder<VectarrPostgresDBContext>().UseInMemoryDatabase(name).Options);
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
