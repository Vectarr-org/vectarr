using System.Net;
using System.Net.Mail;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Vectarr.Palooza.ApiBusiness.IServices;
using Vectarr.Palooza.ApiBusiness.Services.BidLotServices;
using Vectarr.Palooza.Classes.Api;
using Vectarr.Palooza.Classes.Jobs;
using Vectarr.Palooza.Classes.Privacy;
using Vectarr.Palooza.Classes.Webhooks;
using Vectarr.Palooza.Context;
using Vectarr.Palooza.CoreClasses.Enums;
using Vectarr.Palooza.Model;
using Xunit;

namespace Vectarr.Palooza.Tests
{
    public class BidNotificationTests
    {
        [Fact]
        public void CheckoutAddressBeatsProfileAndShopsNeverSeePostal()
        {
            var stored = new JobShipToFields();
            var checkout = new JobShipToFields { City = "Austin", State = "TX", PostalCode = "78702", Country = "US" };
            var profile = new JobShipToFields { City = "Dallas", State = "TX", PostalCode = "75201", Country = "US" };
            var resolved = JobShipToRules.Resolve(stored, checkout, profile);
            Assert.Equal("Austin", resolved.City);
            Assert.Equal("78702", resolved.PostalCode);

            var shop = JobShipToRules.ForShop(resolved);
            Assert.Equal("Austin", shop.City);
            Assert.Equal("TX", shop.State);
            Assert.Equal("US", shop.Country);
            Assert.Null(shop.PostalCode);

            var fallback = JobShipToRules.Resolve(new JobShipToFields(), checkout: null, profile);
            Assert.Equal("Dallas", fallback.City);
        }

        [Fact]
        public void ShopJobPayloadUsesTheJobShipToAndHidesPostalAndCompany()
        {
            var job = new JobModel
            {
                ShipToCity = "Austin",
                ShipToState = "TX",
                ShipToPostalCode = "78702",
                ShipToCountry = "US",
                Creator = new CreatorModel
                {
                    Company = "Buyer Co",
                    Address = new AddressModel { City = "Dallas", State = "TX", PostalCode = "75201", Country = CountryEnum.UnitedStates }
                }
            };

            MarketplacePrivacy.Apply(job, MarketplaceViewer.Shop(7));
            Assert.Equal("Austin", job.ShipToCity);
            Assert.Equal("TX", job.ShipToState);
            Assert.Equal("US", job.ShipToCountry);
            Assert.Null(job.ShipToPostalCode);
            Assert.Null(job.Creator!.Company);

            var buyer = new JobModel
            {
                ShipToCity = "Austin",
                ShipToPostalCode = "78702",
                Creator = new CreatorModel { Company = "Buyer Co" }
            };
            MarketplacePrivacy.Apply(buyer, MarketplaceViewer.Buyer());
            Assert.Equal("78702", buyer.ShipToPostalCode);
            Assert.Equal("Buyer Co", buyer.Creator!.Company);
        }

        [Fact]
        public void EmptyJobShipToFallsBackToProfileCityStateCountry()
        {
            var job = new JobModel
            {
                Creator = new CreatorModel
                {
                    Address = new AddressModel { City = "Austin", State = "TX", PostalCode = "78702", Country = CountryEnum.UnitedStates }
                }
            };
            MarketplacePrivacy.Apply(job, MarketplaceViewer.Shop(3));
            Assert.Equal("Austin", job.ShipToCity);
            Assert.Equal("TX", job.ShipToState);
            Assert.Equal("US", job.ShipToCountry);
            Assert.Null(job.ShipToPostalCode);
        }

        [Fact]
        public void DeadlineDateMeansEndOfUtcDayAndPastDeadlinesCloseTheJob()
        {
            Assert.True(BidDeadline.TryParse("2026-12-31", out var utc, out var error));
            Assert.Null(error);
            Assert.Equal(new DateTime(2026, 12, 31, 23, 59, 59, DateTimeKind.Utc), utc);
            Assert.True(BidDeadline.IsOpen(utc, new DateTime(2026, 12, 31, 12, 0, 0, DateTimeKind.Utc)));
            Assert.False(BidDeadline.IsOpen(utc, new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc)));
            Assert.False(BidDeadline.TryParse("next friday", out _, out error));
            Assert.False(string.IsNullOrEmpty(error));

            var now = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);
            Assert.False(WorkshopOpenJobRules.IsOpenForShops(JobStatusEnum.Published, false, false, null, false, now.AddMinutes(-1), now));
            Assert.True(WorkshopOpenJobRules.IsOpenForShops(JobStatusEnum.Published, false, false, null, false, now.AddDays(1), now));
        }

        [Fact]
        public void WebhookGuardBlocksPrivateAndLoopbackTargets()
        {
            Assert.False(WebhookUrlGuard.TryValidate("http://127.0.0.1/hook", null, out _, out _));
            Assert.False(WebhookUrlGuard.TryValidate("http://10.1.2.3/hook", null, out _, out _));
            Assert.False(WebhookUrlGuard.TryValidate("http://192.168.1.9/hook", null, out _, out _));
            Assert.False(WebhookUrlGuard.TryValidate("http://169.254.169.254/latest", null, out _, out _));
            Assert.False(WebhookUrlGuard.TryValidate("http://localhost/hook", null, out _, out _));
            Assert.False(WebhookUrlGuard.TryValidate("http://user:pass@example.com/hook", [IPAddress.Parse("93.184.216.34")], out _, out _));
            Assert.False(WebhookUrlGuard.TryValidate("https://hooks.example/vectarr", [IPAddress.Parse("10.0.0.8")], out _, out _));
            Assert.True(WebhookUrlGuard.TryValidate("https://hooks.example/vectarr", [IPAddress.Parse("93.184.216.34")], out var uri, out var error));
            Assert.Null(error);
            Assert.Equal("https", uri!.Scheme);
        }

        [Fact]
        public void WebhookSignatureRoundTripRejectsATamperedBody()
        {
            var body = "{\"type\":\"bid.received\"}";
            var now = DateTime.UnixEpoch.AddSeconds(1_700_000_000);
            var header = WebhookSigner.Sign("secret", 1_700_000_000, body);
            Assert.True(WebhookSigner.Verify("secret", header, body, now));
            Assert.False(WebhookSigner.Verify("secret", header, body + " ", now));
            Assert.False(WebhookSigner.Verify("other", header, body, now));
            Assert.False(WebhookSigner.Verify("secret", header, body, now.AddHours(1)));
        }

        [Fact]
        public async Task SsrfBlockedWebhookIsNotSentAndAPublicOneIsSigned()
        {
            await using var db = NewDb();
            var dns = new FakeDns();
            var http = new FakeHttp();
            var dispatcher = new WebhookDispatcher(db, dns, http, NullLogger<WebhookDispatcher>.Instance);
            var service = new BuyerWebhookService(db, dns, dispatcher);
            var owner = await Identity(db);

            var blocked = await service.CreateAsync(owner, null, "http://127.0.0.1/hook", CancellationToken.None);
            Assert.Equal(400, blocked.Status);
            Assert.Equal(0, http.Calls);

            dns.Addresses = [IPAddress.Parse("10.2.3.4")];
            var privateName = await service.CreateAsync(owner, null, "https://hooks.example/private", CancellationToken.None);
            Assert.Equal(400, privateName.Status);

            dns.Addresses = [IPAddress.Parse("93.184.216.34")];
            var created = await service.CreateAsync(owner, null, "https://hooks.example/vectarr", CancellationToken.None);
            Assert.Equal(201, created.Status);
            await dispatcher.PublishAsync(owner, "bid.received", new { partNumber = "MC-048" }, CancellationToken.None);
            await dispatcher.ProcessDueAsync(CancellationToken.None);
            Assert.Equal(1, http.Calls);
            Assert.True(WebhookSigner.Verify("whsec_placeholder", http.Signature, http.Body, DateTime.UtcNow) || http.Signature.Contains("v1=", StringComparison.Ordinal));
            var secret = (await db.BuyerWebhooks.SingleAsync()).SigningSecret;
            Assert.True(WebhookSigner.Verify(secret, http.Signature, http.Body, DateTime.UtcNow));
            Assert.DoesNotContain(secret, http.Body);
        }

        [Fact]
        public async Task FailedDeliveryIsRetriedLater()
        {
            await using var db = NewDb();
            var dns = new FakeDns { Addresses = [IPAddress.Parse("93.184.216.34")] };
            var http = new FakeHttp { Status = 500 };
            var dispatcher = new WebhookDispatcher(db, dns, http, NullLogger<WebhookDispatcher>.Instance);
            db.BuyerWebhooks.Add(new BuyerWebhook
            {
                PublicId = Guid.NewGuid(),
                OwnerIdentityId = await Identity(db),
                Url = "https://hooks.example/vectarr",
                SigningSecret = "whsec_test"
            });
            await db.SaveChangesAsync();
            var owner = (await db.BuyerWebhooks.SingleAsync()).OwnerIdentityId;
            await dispatcher.PublishAsync(owner, "bid.received", new { partNumber = "MC-048" }, CancellationToken.None);
            await dispatcher.ProcessDueAsync(CancellationToken.None);
            var delivery = await db.BuyerWebhookDeliveries.SingleAsync();
            Assert.Equal("pending", delivery.State);
            Assert.Equal(1, delivery.AttemptCount);
            Assert.True(delivery.NextAttemptAt > DateTime.UtcNow.AddSeconds(30));
        }

        [Fact]
        public async Task NewBidEmailStaysOffUnlessTheFlagIsOn()
        {
            var sender = new FakeEmail();
            var off = new BidReceivedMailer(sender, Config(false), NullLogger<BidReceivedMailer>.Instance);
            await off.NotifyAsync("buyer@example.com", "MC-048", "Example lot", CancellationToken.None);
            Assert.Equal(0, sender.Sent);

            var on = new BidReceivedMailer(sender, Config(true), NullLogger<BidReceivedMailer>.Instance);
            await on.NotifyAsync("buyer@example.com", "MC-048", "Example lot", CancellationToken.None);
            Assert.Equal(1, sender.Sent);
            Assert.Equal("New bid on your part", sender.LastSubject);
        }

        [Fact]
        public async Task PublicListHidesPartsPastTheDeadline()
        {
            await using var db = NewDb();
            var owner = await Identity(db);
            var lots = new BidLotService(db, new MemoryFileStore(), NullLogger<BidLotService>.Instance);
            var created = await lots.SubmitAsync(new BidLotSubmitRequest
            {
                OwnerIdentityId = owner,
                ManifestFormat = "json",
                ManifestText = """
                    {"name":"Example","clientReference":"LOT-D","shipTo":{"city":"Austin","state":"TX","country":"US"},"bidDeadline":"2020-01-01","parts":[{"partNumber":"BRK-001","partName":"Bracket","quantity":2,"process":"CNC"}]}
                    """,
                Route = "POST /api/bid-lots"
            }, CancellationToken.None);
            Assert.Equal(201, created.StatusCode);
            await lots.SetPublishedAsync(created.Bulk!.Lots[0].Id, true, CancellationToken.None);
            Assert.Empty((await lots.ListPublicAsync(CancellationToken.None)).Lots);

            await lots.SetDeadlineAsync(owner, created.Bulk.Lots[0].Id, new DateTime(2099, 1, 1, 0, 0, 0, DateTimeKind.Utc), CancellationToken.None);
            Assert.Single((await lots.ListPublicAsync(CancellationToken.None)).Lots);
        }

        private static IConfiguration Config(bool enabled)
        {
            return new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["BidNotifications:EmailEnabled"] = enabled ? "true" : "false"
            }).Build();
        }

        private static async Task<int> Identity(VectarrPostgresDBContext db)
        {
            var identity = new Identity { EmailAddress = "buyer@example.com" };
            db.Add(identity);
            await db.SaveChangesAsync();
            return identity.Id;
        }

        private static VectarrPostgresDBContext NewDb()
        {
            var options = new DbContextOptionsBuilder<VectarrPostgresDBContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
            return new VectarrPostgresDBContext(options);
        }

        private sealed class FakeDns : IWebhookDns
        {
            public IReadOnlyList<IPAddress> Addresses { get; set; } = [];
            public Task<IReadOnlyList<IPAddress>> ResolveAsync(string host, CancellationToken cancellationToken) => Task.FromResult(Addresses);
        }

        private sealed class FakeHttp : IWebhookHttpSender
        {
            public int Calls { get; private set; }
            public int Status { get; set; } = 200;
            public string Body { get; private set; } = "";
            public string Signature { get; private set; } = "";
            public Task<(int StatusCode, string? Error)> SendAsync(Uri url, string body, IReadOnlyDictionary<string, string> headers, CancellationToken cancellationToken)
            {
                Calls++;
                Body = body;
                Signature = headers[WebhookSigner.HeaderName];
                return Task.FromResult<(int, string?)>((Status, Status is >= 200 and < 300 ? null : "HTTP " + Status));
            }
        }

        private sealed class FakeEmail : IEmailSender
        {
            public int Sent { get; private set; }
            public string? LastSubject { get; private set; }
            public void Send(MailMessage message) => Capture(message);
            public Task SendAsync(MailMessage message)
            {
                Capture(message);
                return Task.CompletedTask;
            }

            private void Capture(MailMessage message)
            {
                Sent++;
                LastSubject = message.Subject;
            }
        }

        private sealed class MemoryFileStore : IBidLotFileStore
        {
            public Task<StoredBidLotFile> SaveAsync(string originalFileName, Stream content, CancellationToken cancellationToken)
                => Task.FromResult(new StoredBidLotFile("x", 1, "application/octet-stream"));
            public Stream OpenRead(string storedFileName) => throw new FileNotFoundException();
        }
    }
}
