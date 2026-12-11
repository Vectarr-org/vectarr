using System.IO.Compression;
using System.Net;
using System.Text;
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
    public class PackageUploadServiceTests
    {
        [Fact]
        public async Task UploadStaysDraftUntilPublishAndReportsValidation()
        {
            await using var db = NewDb();
            var owner = await Identity(db, "buyer-a@example.com");
            var other = await Identity(db, "buyer-b@example.com");
            await Hook(db, owner);
            var (packages, lots) = Services(db);

            var created = await packages.CreateAsync(owner, null, "synthetic-run", null, CancellationToken.None);
            Assert.Equal(201, created.StatusCode);
            Assert.Equal(PackageUploadStatuses.Draft, created.Page!.Status);
            Assert.Equal(PackageUploadOutcomes.Pending, created.Page.Outcome);
            var id = created.Page.UploadId;

            var warning = await packages.AcceptArchiveAsync(owner, null, id, Inspect(WarningZip()), Files(WarningZip()), CancellationToken.None);
            Assert.Equal(200, warning.StatusCode);
            Assert.Equal(PackageUploadOutcomes.ValidWithWarnings, warning.Validation!.Outcome);
            Assert.Equal(PackageUploadStatuses.Draft, warning.Validation.Status);
            Assert.Null(warning.Validation.PublishedAt);
            Assert.Equal(1, warning.Validation.Counts.WarningCount);
            Assert.Equal(0, warning.Validation.Counts.ErrorCount);
            Assert.NotEmpty(warning.Validation.BidLotIds);

            var storedLots = await db.BidLots.Where(lot => warning.Validation.BidLotIds.Contains(lot.PublicId)).ToListAsync();
            Assert.All(storedLots, lot => Assert.Equal(BidLotStatuses.Draft, lot.Status));
            Assert.All(storedLots, lot => Assert.Null(lot.PublishedAt));
            Assert.Empty((await lots.ListPublicAsync(CancellationToken.None)).Lots);

            var hidden = await packages.GetAsync(other, id, CancellationToken.None);
            Assert.Equal(404, hidden.StatusCode);

            var delivery = await db.BuyerWebhookDeliveries.SingleAsync();
            Assert.Equal("upload.validated", delivery.EventType);
            using var payload = JsonDocument.Parse(delivery.PayloadJson);
            Assert.Equal("upload.validated", payload.RootElement.GetProperty("type").GetString());
            var data = payload.RootElement.GetProperty("data");
            Assert.Equal("validWithWarnings", data.GetProperty("outcome").GetString());
            Assert.Equal(1, data.GetProperty("counts").GetProperty("warningCount").GetInt32());
            Assert.Equal(1, data.GetProperty("warnings").GetArrayLength());

            var alerts = await packages.ListAlertsAsync(PackageUploadAlertStatuses.Open, CancellationToken.None);
            Assert.Single(alerts.Alerts!.Alerts);
            Assert.Equal(id, alerts.Alerts.Alerts[0].UploadId);
            Assert.True(await packages.AcknowledgeAlertAsync(alerts.Alerts.Alerts[0].Id, CancellationToken.None));
            Assert.Empty((await packages.ListAlertsAsync(PackageUploadAlertStatuses.Open, CancellationToken.None)).Alerts!.Alerts);

            var published = await packages.PublishAsync(owner, id, "buyer", CancellationToken.None);
            Assert.Equal(200, published.StatusCode);
            Assert.Equal(PackageUploadStatuses.Published, published.Page!.Status);
            Assert.Equal("buyer", published.Page.PublishedBy);
            Assert.NotNull(published.Page.PublishedAt);
            var publicCards = await lots.ListPublicAsync(CancellationToken.None);
            Assert.Single(publicCards.Lots);
            Assert.Equal("PN-1", publicCards.Lots[0].PartNumber);

            var again = await packages.PublishAsync(null, id, "admin", CancellationToken.None);
            Assert.Equal(200, again.StatusCode);
            Assert.Equal(PackageUploadStatuses.Published, again.Page!.Status);
        }

        [Fact]
        public async Task InvalidPackageIsNotPublishedAndStillAlerts()
        {
            await using var db = NewDb();
            var owner = await Identity(db, "buyer-a@example.com");
            await Hook(db, owner);
            var (packages, lots) = Services(db);
            var created = await packages.CreateAsync(owner, null, null, "same-key", CancellationToken.None);
            var replay = await packages.CreateAsync(owner, null, null, "same-key", CancellationToken.None);
            Assert.Equal(200, replay.StatusCode);
            Assert.True(replay.Page!.Replayed);
            Assert.Equal(created.Page!.UploadId, replay.Page.UploadId);

            var result = await packages.AcceptArchiveAsync(owner, null, created.Page.UploadId, Inspect(MissingFileZip()), Files(MissingFileZip()), CancellationToken.None);
            Assert.Equal(PackageUploadOutcomes.Invalid, result.Validation!.Outcome);
            Assert.Contains(result.Validation.Errors, issue => issue.Code == BidLotIssueCode.MissingFile);
            Assert.Empty(result.Validation.BidLotIds);
            Assert.Empty(await db.BidLots.ToListAsync());
            Assert.Equal(PackageUploadStatuses.Draft, result.Validation.Status);

            var publish = await packages.PublishAsync(owner, created.Page.UploadId, "buyer", CancellationToken.None);
            Assert.Equal(409, publish.StatusCode);
            Assert.Empty((await lots.ListPublicAsync(CancellationToken.None)).Lots);

            var delivery = await db.BuyerWebhookDeliveries.SingleAsync();
            Assert.Contains("invalid", delivery.PayloadJson, StringComparison.Ordinal);
            Assert.Single((await packages.ListAlertsAsync(null, CancellationToken.None)).Alerts!.Alerts);
        }

        [Fact]
        public async Task CleanPackageDoesNotAlert()
        {
            await using var db = NewDb();
            var owner = await Identity(db, "buyer-a@example.com");
            var (packages, _) = Services(db);
            var created = await packages.CreateAsync(owner, null, null, null, CancellationToken.None);
            var result = await packages.AcceptArchiveAsync(owner, null, created.Page!.UploadId, Inspect(CleanZip()), Files(CleanZip()), CancellationToken.None);
            Assert.Equal(PackageUploadOutcomes.Valid, result.Validation!.Outcome);
            Assert.Equal(PackageUploadStatuses.Draft, result.Validation.Status);
            Assert.Empty((await packages.ListAlertsAsync(null, CancellationToken.None)).Alerts!.Alerts);
        }

        private static (PackageUploadService Packages, BidLotService Lots) Services(VectarrPostgresDBContext db)
        {
            var lots = new BidLotService(db, new MemoryFileStore(), NullLogger<BidLotService>.Instance);
            var notifier = new WebhookDispatcher(db, new NoDns(), new NoHttp(), NullLogger<WebhookDispatcher>.Instance);
            var packages = new PackageUploadService(db, lots, notifier, NullLogger<PackageUploadService>.Instance);
            return (packages, lots);
        }

        private static async Task<int> Identity(VectarrPostgresDBContext db, string email)
        {
            var identity = new Identity { EmailAddress = email };
            db.Add(identity);
            await db.SaveChangesAsync();
            return identity.Id;
        }

        private static async Task Hook(VectarrPostgresDBContext db, int ownerId)
        {
            db.BuyerWebhooks.Add(new BuyerWebhook
            {
                PublicId = Guid.NewGuid(),
                OwnerIdentityId = ownerId,
                Url = "https://example.com/hooks/vectarr",
                SigningSecret = "whsec_synthetic"
            });
            await db.SaveChangesAsync();
        }

        private static VectarrPostgresDBContext NewDb()
        {
            var options = new DbContextOptionsBuilder<VectarrPostgresDBContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;
            return new VectarrPostgresDBContext(options);
        }

        private static BidLotZipInspection Inspect(byte[] zip)
        {
            using var stream = new MemoryStream(zip);
            return BidLotZipInspector.Read(stream);
        }

        private static IReadOnlyList<BidLotSubmitFile> Files(byte[] zip)
        {
            var inspection = Inspect(zip);
            return inspection.Files.Select(file => new BidLotSubmitFile
            {
                RelativePath = file.RelativePath,
                Length = file.Length,
                Sha256 = file.Sha256,
                Open = () => new MemoryStream(Encoding.UTF8.GetBytes("STEP"))
            }).ToList();
        }

        private static byte[] WarningZip()
        {
            return Zip(
                "part_number,qty,material,process,lot_id,lot_name,file_name,file_count\nPN-1,2,6061-T6,CNC,LOT-1,Synthetic lot,PN-1.step,9\n",
                "lot_id,lot_name,kind,process,part_count,piece_count,parts,reference_files\nLOT-1,Synthetic lot,manufactured,CNC,1,2,PN-1,_reference/LOT-1.pdf\n",
                ["PN-1.step", "_reference/LOT-1.pdf"]);
        }

        private static byte[] MissingFileZip()
        {
            return Zip(
                "part_number,qty,lot_id,file_name\nPN-1,1,LOT-1,missing.step\n",
                "lot_id,lot_name,kind,part_count,piece_count\nLOT-1,Synthetic lot,manufactured,1,1\n",
                ["other.step"]);
        }

        private static byte[] CleanZip()
        {
            return Zip(
                "part_number,qty,material,lot_id,file_name,file_count\nPN-1,1,6061-T6,LOT-1,PN-1.step,1\n",
                "lot_id,lot_name,kind,part_count,piece_count\nLOT-1,Synthetic lot,manufactured,1,1\n",
                ["PN-1.step"]);
        }

        private static byte[] Zip(string manifest, string lots, IReadOnlyList<string> files)
        {
            using var stream = new MemoryStream();
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
            {
                Write(zip, "manifest.csv", manifest);
                Write(zip, "lots.csv", lots);
                foreach (var file in files)
                {
                    Write(zip, file, "STEP");
                }
            }

            return stream.ToArray();
        }

        private static void Write(ZipArchive zip, string name, string text)
        {
            var entry = zip.CreateEntry(name);
            using var writer = new StreamWriter(entry.Open());
            writer.Write(text);
        }

        private sealed class MemoryFileStore : IBidLotFileStore
        {
            public Task<StoredBidLotFile> SaveAsync(string originalFileName, Stream content, CancellationToken cancellationToken)
            {
                return Task.FromResult(new StoredBidLotFile(Guid.NewGuid().ToString("N"), 4, "application/octet-stream"));
            }

            public Stream OpenRead(string storedFileName) => throw new FileNotFoundException();
        }

        private sealed class NoDns : IWebhookDns
        {
            public Task<IReadOnlyList<IPAddress>> ResolveAsync(string host, CancellationToken cancellationToken)
            {
                return Task.FromResult<IReadOnlyList<IPAddress>>([IPAddress.Parse("203.0.113.10")]);
            }
        }

        private sealed class NoHttp : IWebhookHttpSender
        {
            public Task<(int StatusCode, string? Error)> SendAsync(Uri url, string body, IReadOnlyDictionary<string, string> headers, CancellationToken cancellationToken)
            {
                return Task.FromResult<(int, string?)>((200, null));
            }
        }
    }
}
