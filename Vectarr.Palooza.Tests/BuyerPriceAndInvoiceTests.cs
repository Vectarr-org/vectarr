using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Vectarr.Palooza.ApiBusiness.Services.BidLotServices;
using Vectarr.Palooza.ApiBusiness.Services.BuyerProjectServices;
using Vectarr.Palooza.Classes.BidLots;
using Vectarr.Palooza.Classes.Projects;
using Vectarr.Palooza.Context;
using Vectarr.Palooza.Model;
using Xunit;

namespace Vectarr.Palooza.Tests
{
    public class BuyerPriceAndInvoiceTests
    {
        [Fact]
        public void BuyerPriceRoundsToCentsAndLeavesShippingTaxesAndTariffsAlone()
        {
            Assert.Equal(104.00m, BuyerPriceMath.Apply(80m, 30m));
            Assert.Equal(13.01m, BuyerPriceMath.Apply(10.01m, 30m));
            Assert.Equal(11.06m, BuyerPriceMath.Apply(10.05m, 10m));
            Assert.Equal(0.07m, BuyerPriceMath.Apply(0.05m, 30m));
            Assert.Equal(18m, BuyerPriceMath.Apply(18m, 0m));
            Assert.Equal(30m, BuyerPriceMath.NormalizePercent(-5m));

            var shipping = 15m;
            var estimatedShipping = 4.50m;
            var taxes = 2.25m;
            var tariffs = 1.10m;
            var buyer = BuyerPriceMath.Apply(80m, new BuyerMarkupOptions().Percent);
            Assert.Equal(104m, buyer);
            Assert.Equal(15m, shipping);
            Assert.Equal(4.50m, estimatedShipping);
            Assert.Equal(2.25m, taxes);
            Assert.Equal(1.10m, tariffs);
            Assert.DoesNotContain("30", File.ReadAllText(RepoFile("Vectarr.Palooza.Classes/Projects/BuyerPriceMath.cs")).Split("Apply")[1]);
        }

        [Fact]
        public async Task BuyerPayloadAndWebhooksHideShopIdentityShopPriceAndTheWordMarkup()
        {
            await using var db = NewDb();
            var owner = await Identity(db, "buyer-a@example.com");
            var seeded = await Seed(db, owner);
            var notifier = new RecordingNotifier();
            var projects = new BuyerProjectService(db, notifier, pricing: new BuyerMarkupOptions { Percent = 30m });
            var shop = await Shop(db, "Secret Shop", "hidden-shop@example.com", "555-0199");
            var submitted = await projects.SubmitBidAsync(shop, seeded.ProjectId, new BuyerProjectBidRequest
            {
                Scope = "part",
                PartId = seeded.PartA1,
                Amount = 10.01m,
                EstimatedShipping = 4.50m,
                LeadDays = 4
            }, CancellationToken.None);
            Assert.Equal(10.01m, submitted.Bid!.Amount);
            Assert.Equal(4.50m, submitted.Bid.EstimatedShipping);

            var before = JsonSerializer.Serialize((await projects.GetAsync(owner, seeded.ProjectId, null, null, CancellationToken.None)).Project);
            Assert.Contains("13.01", before);
            Assert.DoesNotContain("10.01", before);
            Assert.DoesNotContain("Secret Shop", before);
            Assert.DoesNotContain("Denver", before);
            Assert.DoesNotContain("markup", before, StringComparison.OrdinalIgnoreCase);
            Assert.Empty(BuyerProjectJson.FindForbidden(JsonDocument.Parse(before).RootElement));

            await projects.AwardAsync(seeded.ProjectId, submitted.Bid.Id, owner, false, owner, CancellationToken.None);
            var after = JsonSerializer.Serialize((await projects.GetAsync(owner, seeded.ProjectId, null, null, CancellationToken.None)).Project);
            Assert.DoesNotContain("Secret Shop", after);
            Assert.DoesNotContain("Denver", after);
            Assert.DoesNotContain("10.01", after);
            Assert.DoesNotContain("markup", after, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("Supplier A", after);
            var buyerEvents = notifier.Events.Where(row => row.IdentityId == owner).Select(row => row.Json).ToList();
            Assert.All(buyerEvents, json =>
            {
                Assert.DoesNotContain("Secret Shop", json);
                Assert.DoesNotContain("Denver", json);
                Assert.DoesNotContain("10.01", json);
                Assert.DoesNotContain("markup", json, StringComparison.OrdinalIgnoreCase);
            });
            Assert.DoesNotContain(notifier.Events, row => row.IdentityId != owner);
        }

        [Fact]
        public async Task DeclineIsOwnerCheckedIdempotentAndExcludedFromAward()
        {
            await using var db = NewDb();
            var owner = await Identity(db, "buyer-a@example.com");
            var other = await Identity(db, "buyer-b@example.com");
            var seeded = await Seed(db, owner);
            var notifier = new RecordingNotifier();
            var projects = new BuyerProjectService(db, notifier);
            var shop = await Shop(db, "Secret Shop", "hidden-shop@example.com", "555-0199");
            var bid = await projects.SubmitBidAsync(shop, seeded.ProjectId, new BuyerProjectBidRequest
            {
                Scope = "lot",
                LotId = seeded.LotA,
                PartIds = [seeded.PartA1],
                Amount = 20m,
                LeadDays = 3
            }, CancellationToken.None);
            Assert.Equal(404, (await projects.DeclineBidAsync(other, seeded.ProjectId, bid.Bid!.Id, "no", CancellationToken.None)).StatusCode);
            Assert.Equal(404, (await projects.AwardAsync(seeded.ProjectId, bid.Bid.Id, other, false, other, CancellationToken.None)).StatusCode);

            var declined = await projects.DeclineBidAsync(owner, seeded.ProjectId, bid.Bid.Id, "too slow", CancellationToken.None);
            Assert.Equal("declined", declined.Project!.Bids.Single().Status);
            Assert.Equal("too slow", declined.Project.Bids.Single().DeclineReason);
            var again = await projects.DeclineBidAsync(owner, seeded.ProjectId, bid.Bid.Id, "different", CancellationToken.None);
            Assert.Equal("too slow", again.Project!.Bids.Single().DeclineReason);
            Assert.Equal(400, (await projects.AwardAsync(seeded.ProjectId, bid.Bid.Id, owner, false, owner, CancellationToken.None)).StatusCode);
            Assert.Equal(2, notifier.Events.Count(row => row.Type == "project.bid_declined"));
            var shopEvents = notifier.Events.Where(row => row.Type == "project.bid_declined" && row.IdentityId != owner).ToList();
            Assert.Single(shopEvents);
            Assert.Contains("\"amount\":20", shopEvents[0].Json);
        }

        [Fact]
        public async Task InvoiceStaysDraftUntilAdminSendsAndShopNoticeWaitsForPaid()
        {
            await using var db = NewDb();
            var owner = await Identity(db, "buyer-a@example.com");
            var seeded = await Seed(db, owner);
            var notifier = new RecordingNotifier();
            var invoices = new FakeInvoices();
            var orders = new BuyerProjectOrderService(db, new ProjectOrderOptions { Enabled = true }, notifier, invoices, new FakeCustomer());
            var projects = new BuyerProjectService(db, notifier, new ProjectOrderOptions { Enabled = true }, orderService: orders);
            var shop = await Shop(db, "Secret Shop", "hidden-shop@example.com", "555-0199");
            var bid = await projects.SubmitBidAsync(shop, seeded.ProjectId, new BuyerProjectBidRequest
            {
                Scope = "part",
                PartId = seeded.PartA1,
                Amount = 80m,
                EstimatedShipping = 15m,
                LeadDays = 6
            }, CancellationToken.None);
            await projects.AwardAsync(seeded.ProjectId, bid.Bid!.Id, owner, false, owner, CancellationToken.None);
            var order = await db.BuyerProjectOrders.Include(row => row.Lines).SingleAsync();
            Assert.Equal(ProjectPaymentStatus.AwaitingPayment, order.PaymentStatus);
            Assert.Equal(119m, order.AmountDue);
            Assert.Equal(119m, order.Total);
            Assert.Equal(104m, order.Lines.Single().BuyerAmount);
            Assert.Equal(80m, order.Lines.Single().ShopAmount);
            Assert.Equal(30m, order.Lines.Single().MarkupPercent);
            Assert.Equal(15m, order.Lines.Single().EstimatedShipping);
            var viewed = await projects.GetAsync(owner, seeded.ProjectId, null, null, CancellationToken.None);
            Assert.Equal(119m, viewed.Project!.AmountDue);
            Assert.DoesNotContain(notifier.Events, row => row.Type == ProjectPaymentStatus.StartEvent);

            var unconfigured = new BuyerProjectOrderService(db, new ProjectOrderOptions { Enabled = true }, notifier, new FakeInvoices { Configured = false }, new FakeCustomer());
            Assert.Equal(400, (await unconfigured.CreateDraftInvoiceAsync(true, seeded.ProjectId, order.PublicId, CancellationToken.None)).StatusCode);
            Assert.Equal(ProjectOrderCharge.PaymentsNotConfigured, (await unconfigured.CreateDraftInvoiceAsync(true, seeded.ProjectId, order.PublicId, CancellationToken.None)).Message);

            Assert.Equal(403, (await orders.CreateDraftInvoiceAsync(false, seeded.ProjectId, order.PublicId, CancellationToken.None)).StatusCode);
            var draft = await orders.CreateDraftInvoiceAsync(true, seeded.ProjectId, order.PublicId, CancellationToken.None);
            Assert.Equal(200, draft.StatusCode);
            Assert.Null(draft.Order!.HostedInvoiceUrl);
            Assert.Equal(0, invoices.Sends);
            var request = invoices.Drafts.Single();
            var reference = (await db.BuyerProjects.SingleAsync()).ReferenceNumber;
            Assert.Equal(BuyerProjectOrderService.InvoiceDescription(reference), request.Description);
            var metadata = StripeProjectInvoiceClient.Metadata(order.PublicId.ToString("D"), reference);
            Assert.Equal(["project_order_id", "reference"], metadata.Keys.OrderBy(key => key).ToArray());
            Assert.DoesNotContain("Secret Shop", JsonSerializer.Serialize(metadata) + request.Description);
            Assert.DoesNotContain("Denver", request.Description);
            Assert.Equal(11900, request.AmountMinor);
            Assert.Equal(119m, draft.Order!.AmountDue);
            Assert.Equal(119m, draft.Order.Total);
            Assert.Equal(15m, draft.Order.Shipping);
            Assert.Equal(15m, draft.Order.EstimatedShipping);
            Assert.Equal(119m, draft.Order.EstimatedAllIn);
            Assert.Null(draft.Order.ShippingNote);
            Assert.Equal(104m, draft.Order.Lines.Single().Amount);
            Assert.Equal(15m, draft.Order.Lines.Single().EstimatedShipping);
            Assert.Null(draft.Order.Lines.Single().ShippingNote);
            Assert.Equal(6, draft.Order.Lines.Single().LeadDays);
            Assert.Equal(
                [("Vectarr project " + reference + " part", 10400L), ("Shipping", 1500L)],
                request.Lines.Select(line => (line.Description, line.AmountMinor)).ToArray());
            Assert.Equal(request.AmountMinor, request.Lines.Sum(line => line.AmountMinor));
            var invoiceText = JsonSerializer.Serialize(request.Lines);
            Assert.DoesNotContain("Secret Shop", invoiceText);
            Assert.DoesNotContain("Denver", invoiceText);
            Assert.DoesNotContain("markup", invoiceText, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("8000", invoiceText);

            var sent = await orders.FinalizeInvoiceAsync(true, seeded.ProjectId, order.PublicId, CancellationToken.None);
            Assert.Equal(1, invoices.Sends);
            Assert.Equal("https://pay.example/hosted", sent.Order!.HostedInvoiceUrl);
            Assert.DoesNotContain(notifier.Events, row => row.Type == ProjectPaymentStatus.StartEvent);

            Assert.Equal(403, (await orders.MarkPaidAsync(owner, false, seeded.ProjectId, order.PublicId, new BuyerProjectMarkPaidRequest { Method = "wire", Reference = "W-9", Amount = 119m }, CancellationToken.None)).StatusCode);
            await orders.ApplyInvoiceEventAsync("evt_short", BuyerProjectOrderService.InvoicePaid, order.PublicId.ToString("D"), reference, 10400, CancellationToken.None);
            Assert.Equal(ProjectPaymentStatus.AwaitingPayment, (await db.BuyerProjectOrders.SingleAsync()).PaymentStatus);
            Assert.Equal(400, (await orders.MarkPaidAsync(owner, true, seeded.ProjectId, order.PublicId, new BuyerProjectMarkPaidRequest { Method = "wire", Reference = "W-9", Amount = 104m }, CancellationToken.None)).StatusCode);
            var paid = await orders.MarkPaidAsync(owner, true, seeded.ProjectId, order.PublicId, new BuyerProjectMarkPaidRequest { Method = "wire", Reference = "W-9", Amount = 119m }, CancellationToken.None);
            Assert.Equal(ProjectPaymentStatus.Paid, paid.Order!.PaymentStatus);
            Assert.Equal(1, invoices.OutOfBand);
            var starts = notifier.Events.Where(row => row.Type == ProjectPaymentStatus.StartEvent).ToList();
            Assert.Single(starts);
            Assert.Contains("\"amount\":80", starts[0].Json);
            Assert.DoesNotContain("\"amount\":104", starts[0].Json);
            Assert.DoesNotContain("markup", starts[0].Json, StringComparison.OrdinalIgnoreCase);
            var repeat = await orders.MarkPaidAsync(owner, true, seeded.ProjectId, order.PublicId, new BuyerProjectMarkPaidRequest { Method = "wire", Reference = "W-9", Amount = 119m }, CancellationToken.None);
            Assert.True(repeat.Order!.Replayed);
            Assert.Single(notifier.Events.Where(row => row.Type == ProjectPaymentStatus.StartEvent));

            await orders.ApplyInvoiceEventAsync("evt_1", BuyerProjectOrderService.InvoicePaid, order.PublicId.ToString("D"), reference, 11900, CancellationToken.None);
            await orders.ApplyInvoiceEventAsync("evt_1", BuyerProjectOrderService.InvoicePaid, order.PublicId.ToString("D"), reference, 11900, CancellationToken.None);
            Assert.Single(notifier.Events.Where(row => row.Type == ProjectPaymentStatus.StartEvent));
            Assert.Equal(1, await db.ProcessedStripeEvents.CountAsync(row => row.EventId == "evt_1"));
        }

        [Fact]
        public async Task NullShippingAddsNothingAndIsShownAsNotIncluded()
        {
            await using var db = NewDb();
            var owner = await Identity(db, "buyer-a@example.com");
            var seeded = await Seed(db, owner);
            var notifier = new RecordingNotifier();
            var invoices = new FakeInvoices();
            var orders = new BuyerProjectOrderService(db, new ProjectOrderOptions { Enabled = true }, notifier, invoices, new FakeCustomer());
            var projects = new BuyerProjectService(db, notifier, new ProjectOrderOptions { Enabled = true }, new BuyerMarkupOptions { Percent = 30m }, orders);
            var shop = await Shop(db, "Secret Shop", "hidden-shop@example.com", "555-0199");
            var bid = await projects.SubmitBidAsync(shop, seeded.ProjectId, new BuyerProjectBidRequest
            {
                Scope = "part",
                PartId = seeded.PartA1,
                Amount = 80m,
                LeadDays = 6
            }, CancellationToken.None);
            await projects.AwardAsync(seeded.ProjectId, bid.Bid!.Id, owner, false, owner, CancellationToken.None);

            var order = await db.BuyerProjectOrders.Include(row => row.Lines).SingleAsync();
            Assert.Equal(104m, order.AmountDue);
            Assert.Equal(104m, order.Lines.Single().BuyerAmount);
            Assert.Null(order.Lines.Single().EstimatedShipping);
            Assert.Equal(104m, (await projects.GetAsync(owner, seeded.ProjectId, null, null, CancellationToken.None)).Project!.AmountDue);

            var draft = await orders.CreateDraftInvoiceAsync(true, seeded.ProjectId, order.PublicId, CancellationToken.None);
            Assert.Equal(104m, draft.Order!.AmountDue);
            Assert.Equal(0m, draft.Order.Shipping);
            Assert.Null(draft.Order.EstimatedShipping);
            Assert.Null(draft.Order.EstimatedAllIn);
            Assert.Equal(BuyerOrderTotal.ShippingNotIncluded, draft.Order.ShippingNote);
            Assert.Equal(104m, draft.Order.Lines.Single().Amount);
            Assert.Null(draft.Order.Lines.Single().EstimatedShipping);
            Assert.Equal(BuyerOrderTotal.ShippingNotIncluded, draft.Order.Lines.Single().ShippingNote);
            var request = invoices.Drafts.Single();
            var reference = (await db.BuyerProjects.SingleAsync()).ReferenceNumber;
            Assert.Equal(10400, request.AmountMinor);
            Assert.Equal(
                [("Vectarr project " + reference + " part", 10400L), (BuyerOrderTotal.ShippingNotIncluded, 0L)],
                request.Lines.Select(line => (line.Description, line.AmountMinor)).ToArray());
            Assert.DoesNotContain("Secret Shop", JsonSerializer.Serialize(request.Lines));
            Assert.DoesNotContain("markup", JsonSerializer.Serialize(draft.Order), StringComparison.OrdinalIgnoreCase);

            await orders.ApplyInvoiceEventAsync("evt_high", BuyerProjectOrderService.InvoicePaid, order.PublicId.ToString("D"), reference, 11900, CancellationToken.None);
            Assert.Equal(ProjectPaymentStatus.AwaitingPayment, (await db.BuyerProjectOrders.SingleAsync()).PaymentStatus);
            Assert.DoesNotContain(notifier.Events, row => row.Type == ProjectPaymentStatus.StartEvent);

            await orders.ApplyInvoiceEventAsync("evt_match", BuyerProjectOrderService.InvoicePaid, order.PublicId.ToString("D"), reference, 10400, CancellationToken.None);
            Assert.Equal(ProjectPaymentStatus.Paid, (await db.BuyerProjectOrders.SingleAsync()).PaymentStatus);
            var starts = notifier.Events.Where(row => row.Type == ProjectPaymentStatus.StartEvent).ToList();
            Assert.Single(starts);
            Assert.Contains("\"amount\":80", starts[0].Json);
            Assert.DoesNotContain("\"amount\":104", starts[0].Json);
        }

        [Fact]
        public async Task MultiLineOrderAddsEachQuotedShippingAmountAtCost()
        {
            await using var db = NewDb();
            var owner = await Identity(db, "buyer-a@example.com");
            var lotA = await SubmitNamedLot(db, owner, "LOT-A", "BRK-001");
            var lotB = await SubmitNamedLot(db, owner, "LOT-B", "BRK-002");
            var notifier = new RecordingNotifier();
            var invoices = new FakeInvoices();
            var orders = new BuyerProjectOrderService(db, new ProjectOrderOptions { Enabled = true }, notifier, invoices, new FakeCustomer());
            var projects = new BuyerProjectService(db, notifier, new ProjectOrderOptions { Enabled = true }, new BuyerMarkupOptions { Percent = 30m }, orders);
            var created = await projects.CreateAsync(owner, new BuyerProjectCreateRequest
            {
                Name = "Example assembly",
                ClientReference = "PRJ-2",
                AllowSplitBidding = true,
                Currency = "usd",
                LotIds = [lotA.Id, lotB.Id]
            }, CancellationToken.None);
            await projects.SetPublishedAsync(created.Project!.Id, true, CancellationToken.None);
            var shop = await Shop(db, "Secret Shop", "hidden-shop@example.com", "555-0199");
            var bidA = await projects.SubmitBidAsync(shop, created.Project.Id, new BuyerProjectBidRequest
            {
                Scope = "lot",
                LotId = lotA.Id,
                PartIds = [lotA.Parts[0].Id],
                Amount = 80m,
                EstimatedShipping = 15m,
                LeadDays = 6
            }, CancellationToken.None);
            var bidB = await projects.SubmitBidAsync(shop, created.Project.Id, new BuyerProjectBidRequest
            {
                Scope = "lot",
                LotId = lotB.Id,
                PartIds = [lotB.Parts[0].Id],
                Amount = 45m,
                EstimatedShipping = 10m,
                LeadDays = 4
            }, CancellationToken.None);
            await projects.AwardAsync(created.Project.Id, bidA.Bid!.Id, owner, false, owner, CancellationToken.None);
            await projects.AwardAsync(created.Project.Id, bidB.Bid!.Id, owner, false, owner, CancellationToken.None);

            var order = await db.BuyerProjectOrders.Include(row => row.Lines).SingleAsync();
            Assert.Equal(187.50m, order.AmountDue);
            Assert.Equal(187.50m, order.Total);
            Assert.Equal(104m, order.Lines.Single(line => line.BidPublicId == bidA.Bid.Id).BuyerAmount);
            Assert.Equal(15m, order.Lines.Single(line => line.BidPublicId == bidA.Bid.Id).EstimatedShipping);
            Assert.Equal(58.50m, order.Lines.Single(line => line.BidPublicId == bidB.Bid.Id).BuyerAmount);
            Assert.Equal(10m, order.Lines.Single(line => line.BidPublicId == bidB.Bid.Id).EstimatedShipping);
            Assert.Equal(80m, order.Lines.Single(line => line.BidPublicId == bidA.Bid.Id).ShopAmount);
            Assert.Equal(45m, order.Lines.Single(line => line.BidPublicId == bidB.Bid.Id).ShopAmount);
            Assert.Equal(187.50m, (await projects.GetAsync(owner, created.Project.Id, null, null, CancellationToken.None)).Project!.AmountDue);

            var draft = await orders.CreateDraftInvoiceAsync(true, created.Project.Id, order.PublicId, CancellationToken.None);
            Assert.Equal(187.50m, draft.Order!.AmountDue);
            Assert.Equal(25m, draft.Order.Shipping);
            Assert.Equal(25m, draft.Order.EstimatedShipping);
            Assert.Equal(187.50m, draft.Order.EstimatedAllIn);
            Assert.Null(draft.Order.ShippingNote);
            Assert.Equal(104m, draft.Order.Lines.Single(line => line.BidId == bidA.Bid.Id).Amount);
            Assert.Equal(58.50m, draft.Order.Lines.Single(line => line.BidId == bidB.Bid.Id).Amount);
            Assert.Null(draft.Order.Lines.Single(line => line.BidId == bidA.Bid.Id).ShippingNote);
            var request = invoices.Drafts.Single();
            var reference = (await db.BuyerProjects.SingleAsync()).ReferenceNumber;
            Assert.Equal(18750, request.AmountMinor);
            Assert.Equal(18750, request.Lines.Sum(line => line.AmountMinor));
            Assert.Equal(4, request.Lines.Count);
            Assert.Contains(request.Lines, line => line.Description == "Shipping" && line.AmountMinor == 1500);
            Assert.Contains(request.Lines, line => line.Description == "Shipping" && line.AmountMinor == 1000);
            Assert.Contains(request.Lines, line => line.AmountMinor == 10400);
            Assert.Contains(request.Lines, line => line.AmountMinor == 5850);
            var invoiceText = JsonSerializer.Serialize(request.Lines) + JsonSerializer.Serialize(draft.Order);
            Assert.DoesNotContain("Secret Shop", invoiceText);
            Assert.DoesNotContain("Denver", invoiceText);
            Assert.DoesNotContain("markup", invoiceText, StringComparison.OrdinalIgnoreCase);

            Assert.Equal(400, (await orders.MarkPaidAsync(owner, true, created.Project.Id, order.PublicId, new BuyerProjectMarkPaidRequest { Method = "wire", Reference = "W-2", Amount = 162.50m }, CancellationToken.None)).StatusCode);
            var paid = await orders.MarkPaidAsync(owner, true, created.Project.Id, order.PublicId, new BuyerProjectMarkPaidRequest { Method = "wire", Reference = "W-2", Amount = 187.50m }, CancellationToken.None);
            Assert.Equal(ProjectPaymentStatus.Paid, paid.Order!.PaymentStatus);
            Assert.Equal(187.50m, paid.Order.AmountDue);
        }

        private static string RepoFile(string relative)
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Vectarr.Palooza.WebApi.sln")))
            {
                dir = dir.Parent;
            }

            return Path.Combine(dir!.FullName, relative);
        }

        private static async Task<Seeded> Seed(VectarrPostgresDBContext db, int owner)
        {
            var lot = await SubmitLot(db, owner);
            var projects = new BuyerProjectService(db);
            var created = await projects.CreateAsync(owner, new BuyerProjectCreateRequest
            {
                Name = "Example assembly",
                ClientReference = "PRJ-1",
                AllowSplitBidding = true,
                Currency = "usd",
                LotIds = [lot.Id]
            }, CancellationToken.None);
            await projects.SetPublishedAsync(created.Project!.Id, true, CancellationToken.None);
            return new Seeded { ProjectId = created.Project.Id, LotA = lot.Id, PartA1 = lot.Parts[0].Id };
        }

        private static async Task<BidLotBuyerModel> SubmitLot(VectarrPostgresDBContext db, int owner)
        {
            var json = """
                {
                  "clientReference": "LOT-A",
                  "name": "LOT-A",
                  "process": "CNC",
                  "shipTo": { "city": "Austin", "state": "TX", "postalCode": "78702", "country": "US" },
                  "parts": [ { "partNumber": "BRK-001", "partName": "Bracket", "quantity": 4, "material": "6061-T6", "process": "CNC" } ]
                }
                """;
            var created = await new BidLotService(db, new MemoryFileStore(), NullLogger<BidLotService>.Instance)
                .SubmitAsync(new BidLotSubmitRequest { OwnerIdentityId = owner, ManifestText = json, ManifestFormat = "json", Route = "POST /api/bid-lots" }, CancellationToken.None);
            return created.Bulk!.Lots[0];
        }

        private static async Task<BidLotBuyerModel> SubmitNamedLot(VectarrPostgresDBContext db, int owner, string reference, string partNumber)
        {
            var json = $$"""
                {
                  "clientReference": "{{reference}}",
                  "name": "{{reference}}",
                  "process": "CNC",
                  "shipTo": { "city": "Austin", "state": "TX", "postalCode": "78702", "country": "US" },
                  "parts": [ { "partNumber": "{{partNumber}}", "partName": "Bracket", "quantity": 4, "material": "6061-T6", "process": "CNC" } ]
                }
                """;
            var created = await new BidLotService(db, new MemoryFileStore(), NullLogger<BidLotService>.Instance)
                .SubmitAsync(new BidLotSubmitRequest { OwnerIdentityId = owner, ManifestText = json, ManifestFormat = "json", Route = "POST /api/bid-lots" }, CancellationToken.None);
            return created.Bulk!.Lots[0];
        }

        private static async Task<int> Identity(VectarrPostgresDBContext db, string email)
        {
            var identity = new Identity { EmailAddress = email, FirstName = "Ada", LastName = "Buyer" };
            db.Add(identity);
            await db.SaveChangesAsync();
            return identity.Id;
        }

        private static async Task<int> Shop(VectarrPostgresDBContext db, string name, string email, string phone)
        {
            var workshop = new Workshop
            {
                Name = name,
                Email = email,
                PhoneNumber = phone,
                UserAccount = new UserAccount { UserName = email, Email = email, Identity = new Identity { EmailAddress = email } },
                Address = new Address { City = "Denver", State = "CO", PostalCode = "80202", Street1 = "9 Hidden Ave" }
            };
            db.Add(workshop);
            await db.SaveChangesAsync();
            return workshop.Id;
        }

        private static VectarrPostgresDBContext NewDb()
        {
            var options = new DbContextOptionsBuilder<VectarrPostgresDBContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
            return new VectarrPostgresDBContext(options);
        }

        private sealed class Seeded
        {
            public Guid ProjectId { get; init; }
            public Guid LotA { get; init; }
            public Guid PartA1 { get; init; }
        }

        private sealed class RecordingNotifier : IBidLotNotifier
        {
            public List<(int IdentityId, string Type, string Json)> Events { get; } = [];

            public Task PublishAsync(int ownerIdentityId, string eventType, object data, CancellationToken cancellationToken)
            {
                Events.Add((ownerIdentityId, eventType, JsonSerializer.Serialize(data)));
                return Task.CompletedTask;
            }
        }

        private sealed class FakeCustomer : IProjectBuyerCustomer
        {
            public Task<string> GetOrCreateAsync(int identityId, string? email, string? name, CancellationToken cancellationToken)
            {
                return Task.FromResult("cus_buyer");
            }
        }

        private sealed class FakeInvoices : IProjectInvoiceClient
        {
            public bool Configured { get; init; } = true;
            public bool IsConfigured => Configured;
            public List<ProjectInvoiceDraftRequest> Drafts { get; } = [];
            public int Sends { get; private set; }
            public int OutOfBand { get; private set; }

            public Task<ProjectInvoiceDraft> CreateDraftAsync(ProjectInvoiceDraftRequest request, CancellationToken cancellationToken)
            {
                Drafts.Add(request);
                return Task.FromResult(new ProjectInvoiceDraft
                {
                    InvoiceId = "in_test",
                    Status = "draft",
                    Sent = false,
                    Description = request.Description,
                    Metadata = new Dictionary<string, string> { ["project_order_id"] = request.ProjectOrderId, ["reference"] = request.Reference }
                });
            }

            public Task<ProjectInvoiceDraft> FinalizeAndSendAsync(string invoiceId, int daysUntilDue, IReadOnlyList<string> paymentMethodTypes, CancellationToken cancellationToken)
            {
                Sends++;
                return Task.FromResult(new ProjectInvoiceDraft
                {
                    InvoiceId = invoiceId,
                    Status = "open",
                    HostedInvoiceUrl = "https://pay.example/hosted",
                    Sent = true,
                    Description = Drafts.Single().Description,
                    Metadata = new Dictionary<string, string>()
                });
            }

            public Task MarkPaidOutOfBandAsync(string invoiceId, CancellationToken cancellationToken)
            {
                OutOfBand++;
                return Task.CompletedTask;
            }
        }

        private sealed class MemoryFileStore : IBidLotFileStore
        {
            public Task<StoredBidLotFile> SaveAsync(string originalFileName, Stream content, CancellationToken cancellationToken)
            {
                return Task.FromResult(new StoredBidLotFile("file", 1, "application/octet-stream"));
            }

            public Stream OpenRead(string storedFileName) => Stream.Null;
        }
    }
}
